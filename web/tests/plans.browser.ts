import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import '../src/look/base.css';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import type { PlanDetail, PlanView } from '../src/api/types.gen';
import { emptyCompany, sampleCompany, type Company } from '../src/sample/company';
import SheetHost from '../src/frame/SheetHost.svelte';
import { layout } from '../src/frame/layout.svelte';
import { spoken } from '../src/frame/announce.svelte';
import { forgetSent } from '../src/parts/calls.svelte';
import { late } from '../src/parts/late';
import { forgetLate } from './support/late';
import { panel } from '../src/views/plans';
import { forgetLastClick, setGuard } from './support/clicks';
import { asked } from '../src/views/plans/opened.svelte';
import { pick, start } from './support/runningCompany';
import { calm } from './support/frames';
import { held } from './support/held';

const title = 'Anleitung neu gliedern';
const markdown = 'Erster Absatz.\n\nZweiter Absatz.';

beforeEach(async () => {
  await page.viewport(640, 900);
  setGuard(0);
  forgetLastClick();
  forgetSent();
  forgetLate();
});

afterEach(() => {
  setGuard(undefined);
  layout.closeSheet();
  live.stop();
});

async function show(): Promise<void> {
  layout.panels = [panel];
  layout.openPanel(panel.id);
  await render(SheetHost);
}

const waiting = (company: Company) =>
  company.sections.plans.find((plan) => plan.stage === 'waitsForYou')!;

function detail(plan: PlanView, changes: Partial<PlanDetail> = {}): PlanDetail {
  return { plan, markdown, steps: [], comments: [], ...changes };
}

function companyWith(changes: Partial<PlanDetail> = {}): Company {
  const company = sampleCompany();
  const get = company.calls['plans.get'];
  company.calls['plans.get'] = (request) =>
    request.planId === waiting(company).id ? detail(waiting(company), changes) : get(request);
  return company;
}

async function openPlan(company: Company, name = title) {
  const host = start(company);
  await show();
  await pick(new RegExp(name));
  await calm();
  return host;
}

const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const text = (content: string | RegExp) => page.getByText(content);

test('plans_stand_in_their_groups', async () => {
  start(sampleCompany());
  await show();

  await expect.element(page.getByRole('list', { name: 'Wartet auf dich' })).toBeVisible();
  await expect
    .element(page.getByRole('list', { name: 'In Arbeit' }))
    .toMatchTextContent('Alte Dateien aufräumen');
  await expect.element(page.getByRole('list', { name: 'Fertig' })).toBeVisible();
  expect(document.querySelectorAll('li')).toHaveLength(4);
});

test('no_open_plan_is_said', async () => {
  start(emptyCompany());
  await show();

  await expect
    .element(
      text("Kein Plan offen. Kreuz im Chat ‚Erst planen' an, wenn du vorher einen sehen willst."),
    )
    .toBeVisible();
});

test('comment_sticks_to_its_paragraph', async () => {
  const company = companyWith({
    comments: [
      { block: 1, quote: 'Zweiter Absatz.', text: 'Zu knapp.', at: '2026-01-15T11:00:00.000Z' },
      { block: 2, quote: 'Gestrichen.', text: 'Das fehlt.', at: '2026-01-15T11:00:00.000Z' },
    ],
  });
  const comment = vi.fn(() => ({}));
  company.calls['plans.comment'] = comment;
  await openPlan(company);

  const blocks = document.querySelectorAll('[data-block]');
  expect(blocks[1]!.textContent).toContain('Zu knapp.');
  expect(blocks[0]!.textContent).not.toContain('Zu knapp.');
  await expect.element(text('Zu einer früheren Fassung')).toBeVisible();

  button(/Anmerken: Erster Absatz/)
    .element()
    .focus();
  await userEvent.keyboard('{Enter}');
  await userEvent.keyboard('Bitte kürzer{Enter}');
  await expect
    .poll(() => comment.mock.lastCall?.[0 as never])
    .toEqual({
      planId: waiting(company).id,
      version: 2,
      block: 1,
      quote: 'Erster Absatz.',
      text: 'Bitte kürzer',
    });
});

test('failed_comment_keeps_the_text', async () => {
  const company = companyWith();
  company.calls['plans.comment'] = () => {
    throw new CallProblem('failed');
  };
  await openPlan(company);
  await button(/Anmerken: Erster Absatz/).click();
  await page.getByRole('textbox').fill('Bitte kürzer');
  await button('Merken').click();

  await expect.element(text('Anmerkung nicht gespeichert. Versuch es noch einmal.')).toBeVisible();
  await expect.element(page.getByRole('textbox')).toHaveValue('Bitte kürzer');
});

async function offerNewVersion(company: Company) {
  const old = waiting(company);
  const host = await openPlan(company);
  const next = { ...old, id: 'next', version: 3 };
  company.calls['plans.get'] = () => detail(next, { markdown: 'Ganz neu.' });
  host.push({ name: 'plans', items: [next], removed: [old.id] });
  await calm();
}

test('new_version_is_offered_not_forced', async () => {
  await offerNewVersion(companyWith());

  await expect.element(text('Es gibt eine neue Fassung')).toBeVisible();
  await expect.element(text('Erster Absatz.')).toBeVisible();
  expect(text('Ganz neu.').query()).toBeNull();
  await button('Ansehen').click();
  await expect.element(text('Ganz neu.')).toBeVisible();
  expect(text('Es gibt eine neue Fassung').query()).toBeNull();
});

test('old_version_cannot_be_approved', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await offerNewVersion(company);

  await expect.element(button('Freigeben')).toBeDisabled();
  await expect
    .element(text('Inzwischen gibt es Fassung 3. Sieh sie dir an, bevor du freigibst.'))
    .toBeVisible();
  expect(decide).not.toHaveBeenCalled();
});

test('approving_sends_the_version_on_the_screen', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await openPlan(company);
  await button('Freigeben').click();

  await expect
    .poll(() => decide.mock.lastCall?.[0 as never])
    .toEqual({
      planId: waiting(company).id,
      version: 2,
      approved: true,
      reason: null,
    });
});

test('returning_a_plan_needs_a_reason', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await openPlan(company);
  await button('Zurückgeben').click();
  await button('Zurückgeben').click();

  await expect.element(text('Schreib kurz, warum du ihn zurückgibst.')).toBeVisible();
  expect(decide).not.toHaveBeenCalled();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');
  await button('Zurückgeben').click();
  await expect
    .poll(() => decide.mock.lastCall?.[0 as never])
    .toMatchObject({ approved: false, reason: 'Erst die Beispiele' });
});

test('deviation_shows_its_reason', async () => {
  await openPlan(sampleCompany(), 'Summe einer CSV-Spalte');

  await expect.element(text(/Die Datei nutzt Semikolon statt Komma/)).toBeVisible();
});

test('step_shows_who_and_how_far', async () => {
  await openPlan(sampleCompany(), 'Summe einer CSV-Spalte');

  const steps = page.getByRole('list', { name: 'Schritte' }).getByRole('listitem');
  await expect.element(steps.nth(0)).toMatchTextContent(/Eingabedatei lesen.*Kai Nowak.*Fertig/);
  await expect.element(steps.nth(2)).toMatchTextContent(/Paul Ebner.*Wartet/);
});

test('failed_loading_can_be_tried_again', async () => {
  const company = companyWith();
  const get = company.calls['plans.get'];
  company.calls['plans.get'] = () => {
    throw new CallProblem('failed');
  };
  await openPlan(company);
  await expect.element(text('Nicht geladen.')).toBeVisible();

  company.calls['plans.get'] = get;
  await button('Noch einmal laden').click();
  await expect.element(text('Erster Absatz.')).toBeVisible();
});

test('back_returns_to_the_row', async () => {
  await openPlan(companyWith());
  await button('Pläne').click();

  await expect.element(page.getByRole('button', { name: new RegExp(title) })).toHaveFocus();
});

test('approval_waits_until_the_buttons_were_seen', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  setGuard(60_000);
  await openPlan(company);
  await button('Freigeben').click();

  expect(decide).not.toHaveBeenCalled();
});

test('one_answer_locks_both_buttons', async () => {
  const company = companyWith();
  let answer!: () => void;
  const decide = vi.fn(
    () => new Promise<Record<string, never>>((done) => (answer = () => done({}))),
  );
  // the host's answer is held back
  company.calls['plans.decide'] = decide as never;
  await openPlan(company);
  await button('Freigeben').click();

  await expect.element(button('Zurückgeben')).toHaveAttribute('aria-disabled', 'true');
  answer();
  await expect.element(text('Freigegeben.')).toBeVisible();
  expect(button('Freigeben').query()).toBeNull();
  expect(button('Zurückgeben').query()).toBeNull();
  expect(decide).toHaveBeenCalledOnce();
});

test('asked_plan_takes_the_place_of_the_open_one', async () => {
  const company = companyWith();
  await openPlan(company);
  const other = company.sections.plans.find((plan) => plan.title === 'Summe einer CSV-Spalte')!;
  asked.id = other.id;
  layout.openPanel(panel.id);

  await expect.element(text(/Die Datei nutzt Semikolon statt Komma/)).toBeVisible();
  expect(asked.id).toBeNull();
});

test('half_written_comment_is_kept', async () => {
  await openPlan(companyWith());
  await button(/Anmerken: Erster Absatz/).click();
  await page.getByRole('textbox').fill('halb');
  await button(/Anmerken: Zweiter Absatz/).click();
  await expect.element(page.getByRole('textbox')).toHaveValue('');
  await button(/Anmerken: Erster Absatz/).click();

  await expect.element(page.getByRole('textbox')).toHaveValue('halb');
});

test('nothing_loaded_is_not_no_plan', async () => {
  const company = emptyCompany();
  company.sections.host = [{ ...company.sections.host[0]!, phase: 'noDatabase' }];
  start(company);
  await show();

  await expect.element(text('Noch nichts geladen.')).toBeVisible();
  expect(text(/Kein Plan offen/).query()).toBeNull();
});

test('a_failed_reload_is_said_and_keeps_the_text', async () => {
  const company = companyWith();
  const host = await openPlan(company);
  const get = company.calls['plans.get'];
  company.calls['plans.get'] = () => {
    throw new CallProblem('failed');
  };

  host.push({
    name: 'plans',
    items: [{ ...waiting(company), changedAt: new Date().toISOString() }],
    removed: [],
  });

  await expect.element(text('Nicht geladen.')).toBeVisible();
  await expect.element(text('Erster Absatz.')).toBeVisible();
  company.calls['plans.get'] = get;
  await button('Noch einmal laden').click();
  await expect.element(text('Nicht geladen.')).not.toBeInTheDocument();
});

test('a_plan_outside_the_list_keeps_title_and_way_back', async () => {
  const company = companyWith();
  const plan = waiting(company);
  company.sections.plans = company.sections.plans.filter((other) => other !== plan);
  company.calls['plans.get'] = () => detail({ ...plan, stage: 'replaced' });
  start(company);
  // what an earlier test left is gone with the first state
  await calm();
  asked.id = plan.id;
  await show();

  await expect.element(page.getByRole('heading', { name: title })).toBeVisible();
  await expect.element(button('Pläne')).toBeVisible();
});

const half = 'Du hast eine Anmerkung angefangen. Merke sie oder brich sie ab.';

async function commentOn(block: RegExp, words: string): Promise<void> {
  await button(block).click();
  await page.getByRole('textbox').fill(words);
}

function heldCall(company: Company, name: 'plans.comment' | 'plans.decide') {
  const answer = held<Record<string, never>>();
  company.calls[name] = (() => answer.promise) as never;
  return answer;
}

test('a_failed_comment_is_told_at_its_paragraph_after_another_was_opened', async () => {
  const company = companyWith();
  const comment = heldCall(company, 'plans.comment');
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'Bitte kürzer');
  await button('Merken').click();
  await button(/Anmerken: Zweiter Absatz/).click();
  comment.fail(new CallProblem('failed'));

  const first = () => document.querySelector('[data-block="1"]')!.textContent;
  await expect.poll(first).toContain('Anmerkung nicht gespeichert. Versuch es noch einmal.');
  await button('Weiterschreiben').click();
  await expect.element(page.getByRole('textbox')).toHaveValue('Bitte kürzer');
  await expect.element(text('Anmerkung nicht gespeichert. Versuch es noch einmal.')).toBeVisible();
});

test('a_late_save_leaves_the_field_of_the_other_paragraph_open', async () => {
  const company = companyWith();
  const comment = heldCall(company, 'plans.comment');
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'Bitte kürzer');
  await button('Merken').click();
  await commentOn(/Anmerken: Zweiter Absatz/, 'halb');
  comment.give({});
  await calm();

  await expect.element(page.getByRole('textbox')).toHaveValue('halb');
});

test('a_late_save_keeps_what_was_typed_meanwhile', async () => {
  const company = companyWith();
  const comment = heldCall(company, 'plans.comment');
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'Bitte kürzer');
  await button('Merken').click();
  await userEvent.keyboard('{Escape}');
  await commentOn(/Anmerken: Erster Absatz/, 'Noch etwas');
  comment.give({});
  await calm();

  await expect.element(page.getByRole('textbox')).toHaveValue('Noch etwas');
});

test('a_half_written_comment_keeps_the_plan_from_being_decided', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'halb');
  await button(/Anmerken: Zweiter Absatz/).click();

  await expect.element(button('Freigeben')).toBeDisabled();
  await expect.element(text(half)).toBeVisible();
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');
  await expect.element(button('Zurückgeben')).toBeDisabled();
  expect(decide).not.toHaveBeenCalled();

  await button('Zur Anmerkung').click();
  const comment = page.getByRole('textbox', { name: 'Anmerkung' });
  await expect.element(comment).toHaveFocus();
  await expect.element(comment).toHaveValue('halb');
  await userEvent.keyboard('{Escape}');
  await expect.element(button('Zurückgeben')).toBeEnabled();
  expect(text(half).query()).toBeNull();
});

test('a_sent_approval_of_a_plan_stays_sent_after_closing', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await openPlan(company);
  await button('Freigeben').click();
  await expect.element(text('Freigegeben.')).toBeVisible();

  layout.closeSheet();
  await expect.element(text('Erster Absatz.')).not.toBeInTheDocument();
  layout.openPanel(panel.id);
  await pick(new RegExp(title));

  await expect.element(text('Freigegeben.')).toBeVisible();
  expect(button('Freigeben').query()).toBeNull();
  expect(decide).toHaveBeenCalledOnce();
});

async function closeAndFail(answer: { fail: (problem: unknown) => void }): Promise<void> {
  layout.closeSheet();
  await expect.element(text('Erster Absatz.')).not.toBeInTheDocument();
  answer.fail(new CallProblem('failed'));
}

test('a_decision_that_fails_after_closing_is_told', async () => {
  const company = companyWith();
  const decide = heldCall(company, 'plans.decide');
  await openPlan(company);
  await button('Freigeben').click();
  await closeAndFail(decide);

  const told = `Plan „${title}“ nicht freigegeben: Versuch es noch einmal.`;
  await expect.poll(() => late.newest?.text).toBe(told);
  // and read out, nobody may be looking
  expect(spoken.text.trim()).toBe(told);
  expect(live.problem).toBeNull();
});

test('a_comment_that_fails_after_closing_is_told', async () => {
  const company = companyWith();
  const comment = heldCall(company, 'plans.comment');
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'Bitte kürzer');
  await button('Merken').click();
  await closeAndFail(comment);

  await expect
    .poll(() => late.newest?.text)
    .toBe(`Anmerkung zum Plan „${title}“ nicht gespeichert: Versuch es noch einmal.`);
});

test('a_failed_decision_is_said', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => {
    throw new CallProblem('failed');
  };
  await openPlan(company);
  await button('Freigeben').click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Nicht freigegeben. Versuch es noch einmal.');
  await expect.element(button('Freigeben')).toBeVisible();
  expect(live.problem).toBeNull();
});

test('a_returned_plan_says_so', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => ({});
  await openPlan(company);
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');
  await button('Zurückgeben').click();

  await expect.element(text('Zurückgegeben.')).toBeVisible();
  expect(text('Freigegeben.').query()).toBeNull();
});

test('enter_never_decides_a_plan', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await openPlan(company);
  const press = async (name: string) => {
    (button(name).element() as HTMLElement).focus();
    await userEvent.keyboard('{Enter}');
  };

  await press('Freigeben');
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');
  await press('Zurückgeben');

  expect(decide).not.toHaveBeenCalled();
});

test('a_double_click_does_not_send_a_return', async () => {
  const company = companyWith();
  const decide = vi.fn(() => ({}));
  company.calls['plans.decide'] = decide;
  await openPlan(company);
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');

  button('Zurückgeben')
    .element()
    .dispatchEvent(new MouseEvent('click', { detail: 2, bubbles: true }));

  expect(decide).not.toHaveBeenCalled();
});

test('the_same_number_of_another_chat_is_no_newer_version', async () => {
  const company = companyWith();
  const old = waiting(company);
  const host = await openPlan(company);

  host.push({
    name: 'plans',
    items: [{ ...old, id: 'other', chatId: 'another', version: 3 }],
    removed: [],
  });
  await calm();

  expect(text('Es gibt eine neue Fassung').query()).toBeNull();
  await expect.element(button('Freigeben')).toBeEnabled();
});

test('cancelling_a_failed_comment_forgets_the_failure', async () => {
  const company = companyWith();
  company.calls['plans.comment'] = () => {
    throw new CallProblem('failed');
  };
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'Bitte kürzer');
  await button('Merken').click();
  await expect.element(text('Anmerkung nicht gespeichert. Versuch es noch einmal.')).toBeVisible();

  await button('Abbrechen').click();
  await button(/Anmerken: Erster Absatz/).click();

  await expect.element(page.getByRole('textbox')).toHaveValue('');
  expect(text('Anmerkung nicht gespeichert. Versuch es noch einmal.').query()).toBeNull();
});

test('the_title_stands_once_and_the_blocks_keep_their_numbers', async () => {
  const company = companyWith({ markdown: `## ${title}\n\nErster Absatz.` });
  const comment = vi.fn(() => ({}));
  company.calls['plans.comment'] = comment;
  await openPlan(company);
  await expect.element(text('Erster Absatz.')).toBeVisible();

  expect(page.getByRole('heading', { name: title }).elements()).toHaveLength(1);
  expect(button(/Anmerken: ## /).query()).toBeNull();
  await button(/Anmerken: Erster Absatz/).click();
  await page.getByRole('textbox').fill('Kürzer');
  await button('Merken').click();
  await expect.poll(() => comment.mock.lastCall?.[0 as never]).toMatchObject({ block: 2 });
});

test('a_comment_on_the_left_out_title_stays', async () => {
  const at = '2026-01-15T11:00:00.000Z';
  const comments = [{ block: 1, quote: `## ${title}`, text: 'Anderer Name.', at }];
  await openPlan(companyWith({ markdown: `## ${title}\n\nErster Absatz.`, comments }));

  await expect.element(text('Anderer Name.')).toBeVisible();
});

test('a_long_title_takes_three_lines_in_the_list', async () => {
  const company = sampleCompany();
  const long = 'Die Anleitung von Grund auf neu gliedern '.repeat(12);
  Object.assign(waiting(company), { title: long });
  start(company);
  await show();
  await expect.element(page.getByRole('list', { name: 'Wartet auf dich' })).toBeVisible();

  const shown = page.getByTitle(waiting(company).title).element() as HTMLElement;
  expect(shown.clientHeight).toBeLessThanOrEqual(
    3 * parseFloat(getComputedStyle(shown).lineHeight),
  );
});

test('the_sentence_of_an_approval_takes_the_focus', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => ({});
  await openPlan(company);
  (button('Freigeben').element() as HTMLElement).focus();
  await userEvent.keyboard(' ');

  await expect.element(text('Freigegeben.')).toHaveFocus();
});

test('escape_closes_only_the_reason_and_gives_the_focus_back', async () => {
  await openPlan(companyWith());
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');
  await userEvent.keyboard('{Escape}');

  await expect.element(page.getByRole('textbox', { name: 'Grund' })).not.toBeInTheDocument();
  await expect.element(button('Zurückgeben')).toHaveFocus();
  await expect.element(text('Erster Absatz.')).toBeVisible();
});

test('a_failed_return_says_what_did_not_happen', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => {
    throw new CallProblem('failed');
  };
  await openPlan(company);
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill('Erst die Beispiele');
  await button('Zurückgeben').click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Nicht zurückgegeben. Versuch es noch einmal.');
});

const approve = () => button('Freigeben');

async function returnWith(reason: string): Promise<void> {
  await button('Zurückgeben').click();
  await page.getByRole('textbox', { name: 'Grund' }).fill(reason);
  await button('Zurückgeben').click();
}

async function reopen(): Promise<void> {
  layout.closeSheet();
  await expect.element(text('Erster Absatz.')).not.toBeInTheDocument();
  layout.openPanel(panel.id);
  await pick(new RegExp(title));
}

test('an_approval_the_host_does_not_have_can_be_made_again', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => ({});
  await openPlan(company);
  await approve().click();
  await expect.element(text('Freigegeben.')).toBeVisible();

  start(company);

  await expect.element(approve()).toBeVisible();
  expect(text('Freigegeben.').query()).toBeNull();
});

test('a_returned_plan_that_waits_again_can_be_decided', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => ({});
  const host = await openPlan(company);
  await returnWith('Erst die Beispiele');
  const plan = waiting(company);
  const change = (stage: PlanView['stage'], changedAt: string) =>
    host.push({ name: 'plans', items: [{ ...plan, stage, changedAt }], removed: [] });

  change('returned', '2026-01-15T12:00:00.000Z');
  await expect.element(text('Zurückgegeben.')).toBeVisible();
  change('waitsForYou', '2026-01-15T13:00:00.000Z');

  await expect.element(approve()).toBeVisible();
  expect(page.getByRole('textbox', { name: 'Grund' }).query()).toBeNull();
});

test('a_decision_is_for_one_version', async () => {
  const company = companyWith();
  company.calls['plans.decide'] = () => ({});
  const host = await openPlan(company);
  await approve().click();
  await expect.element(text('Freigegeben.')).toBeVisible();

  host.push({ name: 'plans', items: [{ ...waiting(company), version: 3 }], removed: [] });

  await expect.element(approve()).toBeVisible();
  expect(text('Freigegeben.').query()).toBeNull();
});

test('a_comment_on_its_way_cannot_be_left_and_keeps_the_plan', async () => {
  const company = companyWith();
  const comment = heldCall(company, 'plans.comment');
  await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'Bitte kürzer');
  await userEvent.keyboard('{Enter}');

  await expect.element(button('Abbrechen')).toBeDisabled();
  await userEvent.keyboard('{Escape}');
  await expect.element(page.getByRole('textbox')).toHaveValue('Bitte kürzer');
  await expect.element(approve()).toBeDisabled();
  comment.fail(new CallProblem('failed'));
  await expect.element(page.getByRole('textbox')).toHaveValue('Bitte kürzer');
  await expect.element(approve()).toBeDisabled();
});

test('a_half_written_comment_outlives_the_sheet', async () => {
  await openPlan(companyWith());
  await commentOn(/Anmerken: Erster Absatz/, 'halb');
  await reopen();

  await expect.element(text('Angefangen: halb')).toBeVisible();
  expect(page.getByRole('textbox').query()).toBeNull();
  await expect.element(approve()).toBeDisabled();
  await button('Zur Anmerkung').click();
  await expect.element(page.getByRole('textbox')).toHaveValue('halb');
  await expect.element(page.getByRole('textbox')).toHaveFocus();
});

test('a_half_written_comment_goes_with_the_waiting', async () => {
  const company = companyWith();
  const host = await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'halb');
  const plan = waiting(company);
  const change = (stage: PlanView['stage']) =>
    host.push({ name: 'plans', items: [{ ...plan, stage }], removed: [] });

  change('approved');
  await calm();
  change('waitsForYou');

  await expect.element(approve()).toBeEnabled();
  expect(text(/Angefangen/).query()).toBeNull();
});

test('a_newer_version_says_where_the_comment_is', async () => {
  const company = companyWith();
  const old = waiting(company);
  const host = await openPlan(company);
  await commentOn(/Anmerken: Erster Absatz/, 'halb');

  host.push({ name: 'plans', items: [{ ...old, id: 'next', version: 3 }], removed: [old.id] });

  await expect.element(text(/Deine Anmerkung steht noch an der alten Fassung\./)).toBeVisible();
});

test('the_reason_of_a_failed_return_is_still_there', async () => {
  const company = companyWith();
  const decide = heldCall(company, 'plans.decide');
  await openPlan(company);
  await returnWith('Erst die Beispiele');
  await closeAndFail(decide);
  layout.openPanel(panel.id);
  await pick(new RegExp(title));
  await button('Zurückgeben').click();

  await expect
    .element(page.getByRole('textbox', { name: 'Grund' }))
    .toHaveValue('Erst die Beispiele');
});

test('a_failure_while_the_sheet_fades_is_told', async () => {
  const company = companyWith();
  const decide = heldCall(company, 'plans.decide');
  await openPlan(company);
  await approve().click();

  layout.closeSheet();
  decide.fail(new CallProblem('failed'));

  await expect.poll(() => late.newest?.text).toContain('nicht freigegeben');
});

test('a_failure_under_the_chat_is_told', async () => {
  const company = companyWith();
  const decide = heldCall(company, 'plans.decide');
  layout.width = 640;
  await openPlan(company);
  await approve().click();

  layout.openChat();
  decide.fail(new CallProblem('failed'));

  await expect.poll(() => late.newest?.text).toContain('nicht freigegeben');
  layout.closeChat();
});
