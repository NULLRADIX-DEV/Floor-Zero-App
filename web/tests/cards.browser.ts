import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import type { ApprovalView, ChatEntry, QuestionView } from '../src/api/types.gen';
import { layout } from '../src/frame/layout.svelte';
import '../src/look/base.css';
import { setMotion, timing } from '../src/motion/timing';
import { sampleSource } from '../src/sample/sampleSource';
import { sampleCompany } from '../src/sample/company';
import { forgetSent } from '../src/parts/calls.svelte';
import { late } from '../src/parts/late';
import { forgetLate } from './support/late';
import ApprovalCard from '../src/views/chat/cards/ApprovalCard.svelte';
import PlanCard from '../src/views/chat/cards/PlanCard.svelte';
import PreviewCard from '../src/views/chat/cards/PreviewCard.svelte';
import QuestionCard from '../src/views/chat/cards/QuestionCard.svelte';
import { forgetLastClick } from './support/clicks';
import { calm, frames } from './support/frames';
import { held } from './support/held';
import { heldClock } from './support/heldClock';

const calls = vi.fn<(name: string, request: unknown) => Promise<unknown>>();
const entries = sampleCompany().flows.chat;

const find = (has: (entry: ChatEntry) => boolean) => entries.find(has)!;
const questionEntry = find((entry) => entry.question?.state === 'open');
const approvalEntry = find((entry) => entry.approval?.state === 'open');
const planEntry = find((entry) => entry.plan !== null);
const previewEntry = (kind: string, here = true) =>
  find((entry) => entry.preview?.kind === kind && entry.preview.here === here);

const asking = (change: Partial<QuestionView>): ChatEntry => ({
  ...questionEntry,
  question: { ...questionEntry.question!, ...change },
});
const approving = (change: Partial<ApprovalView>): ChatEntry => ({
  ...approvalEntry,
  approval: { ...approvalEntry.approval!, ...change },
});

const button = (name: string) => page.getByRole('button', { name, exact: true });
const shows = (text: string | RegExp) => expect.element(page.getByText(text)).toBeVisible();
let clock: ReturnType<typeof heldClock>;

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  calls.mockReset();
  calls.mockResolvedValue({});
  live.start({ follow: sampleSource().follow, call: calls as never });
  clock = heldClock();
  forgetLastClick();
  forgetSent();
  forgetLate();
  await calm();
});

afterEach(() => {
  clock.stop();
  live.stop();
});

test('answer_can_be_choice_text_or_both', async () => {
  for (const { choose, words, answer } of [
    { choose: ['Ja'], words: '', answer: 'Ja' },
    { choose: [], words: 'Nur die von 2025.', answer: 'Nur die von 2025.' },
    { choose: ['Ja', 'Nein'], words: ' Nur heute. ', answer: 'Nein\nNur heute.' },
  ]) {
    const card = await render(QuestionCard, { entry: questionEntry });
    await expect.element(button('Antworten')).toBeDisabled();

    for (const option of choose) await page.getByRole('radio', { name: option }).click();
    if (words) await page.getByRole('textbox').fill(words);
    await button('Antworten').click();

    expect(calls).toHaveBeenLastCalledWith('questions.answer', {
      questionId: questionEntry.question!.id,
      answer,
    });
    await expect
      .element(page.getByTestId('answer'))
      .toHaveTextContent(answer.split('\n').join(' '));
    expect(button('Antworten').query()).toBeNull();
    await card.unmount();
    forgetSent();
  }
});

test('typed_text_stays_while_the_question_is_open', async () => {
  const card = await render(QuestionCard, { entry: questionEntry });
  await page.getByRole('textbox').fill('halb fertig');
  await page.getByRole('radio', { name: 'Nein' }).click();

  await card.rerender({ entry: asking({ blocking: false }) });

  await expect.element(page.getByRole('textbox')).toHaveValue('halb fertig');
  await expect.element(page.getByRole('radio', { name: 'Nein' })).toBeChecked();
});

test('blocking_question_says_who_waits', async () => {
  await render(QuestionCard, { entry: questionEntry });

  await shows('Timo Krug wartet auf dich');
});

test('whole_call_is_visible_before_deciding', async () => {
  const long = `Remove-Item ${'x'.repeat(400)}\n${'Zeile\n'.repeat(80)}ENDE\u202e`;
  await render(ApprovalCard, { entry: approving({ call: long }) });

  const call = document.querySelector('pre')!;
  expect(call.textContent).toBe(long.replace('\u202e', '⟨U+202E⟩'));
  expect(call.scrollWidth).toBeLessThanOrEqual(call.clientWidth);
  expect(call.scrollHeight).toBeLessThanOrEqual(call.clientHeight);
  await shows('C:\\work\\shop');
  expect(page.getByText('Der Aufruf ist gekürzt.').query()).toBeNull();
});

test('shortened_call_says_so', async () => {
  const cut = 'echo a [... 120 Zeichen fehlen ...] b';
  await render(ApprovalCard, { entry: approving({ call: cut }) });

  await shows('Der Aufruf ist gekürzt.');
});

test('click_right_after_appearing_does_not_count', async () => {
  await render(ApprovalCard, { entry: approvalEntry });
  await frames(2);
  clock.pass(timing().guard - 1);

  await button('Einmal erlauben').click();
  await button('Ablehnen').click();
  await userEvent.dblClick(button('Einmal erlauben'));
  expect(calls).not.toHaveBeenCalled();

  await clock.rest();
  document.body.style.paddingTop = '40px';
  await frames(2);
  await button('Ablehnen').click();
  expect(calls).not.toHaveBeenCalled();
  document.body.style.paddingTop = '';

  await clock.rest();
  await button('Ablehnen').click();
  expect(calls).toHaveBeenCalledExactlyOnceWith('approvals.decide', {
    approvalId: approvalEntry.approval!.id,
    granted: false,
  });
});

test('double_click_never_confirms', async () => {
  await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  const allow = button('Einmal erlauben').element() as HTMLElement;

  allow.dispatchEvent(new MouseEvent('click', { detail: 2, bubbles: true }));

  expect(calls).not.toHaveBeenCalled();
});

test('enter_never_approves', async () => {
  await render(ApprovalCard, { entry: approvalEntry });
  expect(document.activeElement).toBe(document.body);
  await clock.rest();

  for (const name of ['Einmal erlauben', 'Ablehnen']) {
    (button(name).element() as HTMLElement).focus();
    await userEvent.keyboard('{Enter}');
  }

  expect(calls).not.toHaveBeenCalled();
});

test('lasting_permission_says_so', async () => {
  const lasting = [
    { name: 'dotnet pack', oneFile: false, changed: false },
    { name: 'check.ps1', oneFile: true, changed: true },
  ];
  await render(ApprovalCard, { entry: approving({ lasting }) });

  await shows('Diese Befehle fragen dann nicht mehr.');
  const items = page
    .getByRole('listitem')
    .elements()
    .map((item) => item.textContent!.trim());
  expect(items[0]).toMatch(/dotnet pack.*jeder Befehl dieser Art$/);
  expect(items[1]).toMatch(
    /check\.ps1.*diese Datei, solange ihr Inhalt gleich bleibt.*geändert seit der letzten Erlaubnis/,
  );
  expect(button('Einmal erlauben').query()).toBeNull();
  await clock.rest();
  await button('Immer erlauben').click();

  expect(calls).toHaveBeenCalledExactlyOnceWith('approvals.decide', {
    approvalId: approvalEntry.approval!.id,
    granted: true,
  });
  await shows('Erlaubt');
  expect(button('Ablehnen').query()).toBeNull();
});

test('decided_elsewhere_closes_the_card', async () => {
  const today = new Date();
  today.setHours(14, 24, 0, 0);
  const card = await render(ApprovalCard, { entry: approvalEntry });
  const states: [Partial<ApprovalView>, string][] = [
    [{ state: 'granted', decidedAt: today.toISOString() }, 'Erlaubt um 14:24'],
    [{ state: 'used', decidedAt: null }, 'Erlaubt'],
    [{ state: 'refused' }, 'Abgelehnt'],
    [{ state: 'lapsed' }, 'Nicht mehr nötig, die Arbeit ist beendet.'],
  ];
  for (const [change, text] of states) {
    await card.rerender({ entry: approving(change) });

    await expect.element(page.getByRole('status')).toHaveTextContent(text);
    expect(page.getByRole('button').query()).toBeNull();
  }
  await card.unmount();

  const question = await render(QuestionCard, { entry: questionEntry });
  await question.rerender({ entry: asking({ state: 'closed' }) });
  await shows('Hat sich erledigt.');
  expect(page.getByRole('button').query()).toBeNull();
  await question.unmount();

  await render(PlanCard, {
    entry: { ...planEntry, plan: { ...planEntry.plan!, stage: 'replaced' } },
  });
  await shows('Es gibt eine neue Fassung.');
});

test('refused_decision_shows_why', async () => {
  calls.mockRejectedValue(new CallProblem('refused', 'Darüber ist schon entschieden.'));
  await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  await button('Einmal erlauben').click();

  await expect.element(page.getByRole('alert')).toHaveTextContent('Darüber ist schon entschieden.');
  await expect.element(button('Einmal erlauben')).toBeVisible();
  await expect.element(button('Ablehnen')).toBeVisible();
});

test('refused_answer_shows_why_and_keeps_the_text', async () => {
  calls.mockRejectedValue(new CallProblem('refused', 'Die Frage ist schon beantwortet.'));
  await render(QuestionCard, { entry: questionEntry });
  await page.getByRole('textbox').fill('Ja, bitte');
  await button('Antworten').click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Die Frage ist schon beantwortet.');
  await expect.element(page.getByRole('textbox')).toHaveValue('Ja, bitte');
});

test('plan_card_opens_the_plan', async () => {
  const open = vi.spyOn(layout, 'openPanel');
  await render(PlanCard, { entry: planEntry });

  await shows(planEntry.plan!.title);
  await shows(/Fassung 1 · 3 Schritte/);
  await button('Plan ansehen').click();

  expect(open).toHaveBeenCalledWith('plans');
  open.mockRestore();
});

test('page_preview_runs_in_its_own_box', async () => {
  calls.mockResolvedValue({ url: 'data:text/html,<p>Testseite</p>' });
  await render(PreviewCard, { entry: previewEntry('page') });

  await expect.poll(() => document.querySelector('iframe')).not.toBeNull();
  expect(document.querySelector('iframe')!.getAttribute('sandbox')).toBe('allow-scripts');
  expect(calls).toHaveBeenCalledExactlyOnceWith('previews.open', {
    previewId: previewEntry('page').preview!.id,
  });

  await button('Groß ansehen').click();
  await expect.element(page.getByRole('dialog')).toBeVisible();
  await expect.poll(() => document.querySelector('dialog iframe')).not.toBeNull();
  expect(document.querySelector('dialog iframe')!.getAttribute('sandbox')).toBe('allow-scripts');
  await button('Schließen').click();
  await expect.poll(() => document.querySelector('dialog iframe')).toBeNull();
});

test('large_preview_asks_for_its_link_once', async () => {
  let asked = 0;
  // silent from the fifth call on, so a loop ends instead of filling the memory
  calls.mockImplementation(() =>
    ++asked > 4 ? new Promise(() => {}) : Promise.resolve({ url: 'data:text/html,a' }),
  );
  await render(PreviewCard, { entry: previewEntry('page') });
  await expect.poll(() => asked).toBe(1);

  await button('Groß ansehen').click();
  await frames(30);

  expect(asked).toBe(2);
});

test('preview_that_does_not_load_can_be_tried_again', async () => {
  calls.mockRejectedValueOnce(new CallProblem('offline'));
  calls.mockResolvedValue({ url: 'data:text/html,<p>Testseite</p>' });
  await render(PreviewCard, { entry: previewEntry('page') });

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Floor Zero ist gerade nicht erreichbar.');
  await button('Noch einmal laden').click();

  await expect.poll(() => document.querySelector('iframe')).not.toBeNull();
});

test('file_preview_shows_name_and_size', async () => {
  await render(PreviewCard, { entry: previewEntry('text') });

  await shows('summe.txt');
  await shows('1 KB');
  expect(calls).not.toHaveBeenCalled();
});

test('preview_on_the_other_device_says_where', async () => {
  await render(PreviewCard, { entry: previewEntry('file', false) });

  await shows('Liegt auf Laptop.');
  expect(page.getByRole('button').query()).toBeNull();
  expect(calls).not.toHaveBeenCalled();
});

test('reason_of_an_approval_hides_nothing', async () => {
  await render(ApprovalCard, { entry: approving({ reason: 'Löschen\u3164?' }) });

  await expect
    .element(page.getByRole('heading', { level: 3 }))
    .toHaveTextContent('Löschen⟨U+3164⟩?');
});

test('a_changed_approval_waits_until_it_was_seen', async () => {
  const card = await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();

  // same height, only the words differ
  await card.rerender({ entry: approving({ call: `${approvalEntry.approval!.call}x` }) });
  await frames(2);
  await button('Einmal erlauben').click();

  expect(calls).not.toHaveBeenCalled();
  await clock.rest();
  await button('Einmal erlauben').click();
  expect(calls).toHaveBeenCalledOnce();
});

async function allow(name = 'Einmal erlauben') {
  const card = await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  await button(name).click();
  return card;
}

async function answer() {
  const card = await render(QuestionCard, { entry: questionEntry });
  await page.getByRole('textbox').fill('Ja, bitte');
  await button('Antworten').click();
  return card;
}

function heldAnswer() {
  const answer = held<unknown>();
  calls.mockReturnValue(answer.promise);
  return answer;
}

test('a_sent_approval_does_not_ask_again', async () => {
  const card = await allow();
  await shows('Erlaubt');
  await card.unmount();

  await render(ApprovalCard, { entry: approvalEntry });

  await shows('Erlaubt');
  expect(page.getByRole('button').query()).toBeNull();
});

test('a_sent_answer_does_not_ask_again', async () => {
  const card = await answer();
  await shows('Deine Antwort');
  await card.unmount();

  await render(QuestionCard, { entry: questionEntry });

  await expect.element(page.getByTestId('answer')).toHaveTextContent('Ja, bitte');
  expect(page.getByRole('button').query()).toBeNull();
});

test('an_approval_on_its_way_cannot_be_sent_twice_by_a_new_card', async () => {
  const sending = heldAnswer();
  const card = await allow();
  await card.unmount();

  await render(ApprovalCard, { entry: approvalEntry });

  await expect.element(button('Einmal erlauben')).toHaveAttribute('aria-disabled', 'true');
  await expect.element(button('Ablehnen')).toHaveAttribute('aria-disabled', 'true');
  sending.give({});
  await shows('Erlaubt');
});

test.for([
  ['approval', () => `Zustimmung zu „${approvalEntry.approval!.reason}“ nicht erteilt`, allow],
  ['answer', () => `Antwort auf „${questionEntry.question!.text}“ nicht gesendet`, answer],
] as const)('a_%s_that_fails_after_its_card_is_gone_is_told', async ([, what, send]) => {
  const sending = heldAnswer();
  const card = await send();
  await card.unmount();
  sending.fail(new CallProblem('failed'));

  await expect.poll(() => late.newest?.text).toBe(`${what()}: Versuch es noch einmal.`);
});

test('a_refusal_says_refused', async () => {
  await allow('Ablehnen');

  await expect.element(page.getByRole('status')).toHaveTextContent('Abgelehnt');
});

test('both_buttons_lock_while_a_refusal_is_on_its_way', async () => {
  heldAnswer();
  await allow('Ablehnen');

  await expect.element(button('Ablehnen')).toHaveAttribute('aria-disabled', 'true');
  await expect.element(button('Einmal erlauben')).toHaveAttribute('aria-disabled', 'true');
});

test('a_changed_kind_waits_until_it_was_seen', async () => {
  const kind = { name: 'dotnet pack', oneFile: false, changed: false };
  const card = await render(ApprovalCard, { entry: approving({ lasting: [kind] }) });
  await clock.rest();

  await card.rerender({ entry: approving({ lasting: [{ ...kind, name: 'dotnet push' }] }) });
  await frames(2);
  await button('Immer erlauben').click();

  expect(calls).not.toHaveBeenCalled();
});

test('a_hidden_window_starts_the_rest_anew', async () => {
  await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();

  document.dispatchEvent(new Event('visibilitychange'));
  await frames(2);
  await button('Einmal erlauben').click();

  expect(calls).not.toHaveBeenCalled();
});

test('folder_and_kind_of_an_approval_hide_nothing', async () => {
  const lasting = [{ name: 'check\u202e.ps1', oneFile: true, changed: false }];
  await render(ApprovalCard, { entry: approving({ folder: 'C:\\work\\shop\u3164', lasting }) });

  await shows('C:\\work\\shop⟨U+3164⟩');
  await shows('check⟨U+202E⟩.ps1');
});

test.for([
  ['Einmal erlauben', 'Nicht erlaubt.'],
  ['Ablehnen', 'Nicht abgelehnt.'],
] as const)('a_failed_%s_says_what_did_not_happen', async ([name, said]) => {
  calls.mockRejectedValue(new CallProblem('failed'));
  await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  await button(name).click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent(`${said} Versuch es noch einmal.`);
});

test('the_sentence_of_a_decision_takes_the_focus', async () => {
  await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  (button('Einmal erlauben').element() as HTMLElement).focus();
  await userEvent.keyboard(' ');

  await expect.poll(() => document.activeElement?.textContent).toContain('Erlaubt');
});

test('the_given_answer_takes_the_focus', async () => {
  await render(QuestionCard, { entry: questionEntry });
  await page.getByRole('radio', { name: 'Ja' }).click();
  await button('Antworten').click();

  await expect.poll(() => document.activeElement?.textContent).toContain('Deine Antwort');
});

test('enter_says_how_to_confirm', async () => {
  await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  await expect.element(page.getByText('Mit der Leertaste bestätigen.')).not.toBeInTheDocument();
  (button('Einmal erlauben').element() as HTMLElement).focus();
  await userEvent.keyboard('{Enter}');

  await shows('Mit der Leertaste bestätigen.');
  expect(calls).not.toHaveBeenCalled();
});

test('a_web_page_is_drawn_small_as_a_whole', async () => {
  calls.mockResolvedValue({ url: 'data:text/html,<p>Testseite</p>' });
  await render(PreviewCard, { entry: previewEntry('page') });
  await expect.poll(() => document.querySelector('iframe')).not.toBeNull();

  const frame = document.querySelector('iframe')!;
  expect(frame.clientWidth).toBe(1280);
  const stage = frame.closest('.stage')!;
  await expect
    .poll(() => Math.abs(frame.getBoundingClientRect().width - stage.clientWidth))
    .toBeLessThan(2);
  expect(stage.scrollWidth).toBeLessThanOrEqual(stage.clientWidth);
});

test('a_question_takes_one_answer_by_keyboard', async () => {
  await render(QuestionCard, { entry: questionEntry });
  const radio = (name: string) => page.getByRole('radio', { name });
  await expect.element(page.getByRole('radiogroup')).toBeVisible();

  (radio('Ja').element() as HTMLElement).focus();
  await userEvent.keyboard(' ');
  await userEvent.keyboard('{ArrowRight}');
  await expect.element(radio('Nein')).toBeChecked();
  await expect.element(radio('Ja')).not.toBeChecked();
  await userEvent.keyboard('{Tab}');
  await expect.element(page.getByRole('textbox')).toHaveFocus();
  await button('Antworten').click();

  expect(calls).toHaveBeenLastCalledWith('questions.answer', {
    questionId: questionEntry.question!.id,
    answer: 'Nein',
  });
});

const freshState = async () => {
  const { follow } = sampleSource();
  // without a known epoch the source sends its whole state
  const whole: typeof follow = (_epoch, _after, onBatch, onEnd) => follow(null, 0, onBatch, onEnd);
  live.start({ follow: whole, call: calls as never });
  await calm();
};

test('an_approval_the_host_does_not_have_asks_again', async () => {
  await allow();
  await shows('Erlaubt');

  await freshState();

  await expect.element(button('Einmal erlauben')).toBeVisible();
});

test('an_answer_the_host_does_not_have_asks_again', async () => {
  await answer();
  await shows('Deine Antwort');

  await freshState();

  await expect.element(button('Antworten')).toBeVisible();
});

test('every_approval_has_its_own_decision', async () => {
  const one = await render(ApprovalCard, { entry: approvalEntry });
  await clock.rest();
  await button('Einmal erlauben').click();
  await shows('Erlaubt');
  await one.unmount();

  await render(ApprovalCard, { entry: approving({ id: 'another' }) });

  await expect.element(button('Einmal erlauben')).toBeVisible();
});

test('a_failed_answer_is_still_in_the_next_card', async () => {
  const sending = heldAnswer();
  const card = await render(QuestionCard, { entry: questionEntry });
  await page.getByRole('radio', { name: 'Ja' }).click();
  await page.getByRole('textbox').fill('bitte');
  await button('Antworten').click();
  await card.unmount();
  sending.fail(new CallProblem('failed'));
  await calm();

  await render(QuestionCard, { entry: questionEntry });

  await expect.element(page.getByRole('textbox')).toHaveValue('bitte');
  await expect.element(page.getByRole('radio', { name: 'Ja' })).toBeChecked();
});
