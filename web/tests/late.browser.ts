import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import type { AccountView, ProjectView } from '../src/api/types.gen';
import { spoken } from '../src/frame/announce.svelte';
import Strip from '../src/frame/Strip.svelte';
import '../src/look/base.css';
import { setMotion } from '../src/motion/timing';
import { forgetSent } from '../src/parts/calls.svelte';
import { late, tellLate } from '../src/parts/late';
import { sampleCompany } from '../src/sample/company';
import Accounts from '../src/views/accounts/Accounts.svelte';
import Memory from '../src/views/memory/Memory.svelte';
import Project from '../src/views/projects/Project.svelte';
import { forgetLastClick, setGuard } from './support/clicks';
import { changedSource } from './support/company';
import { calm } from './support/frames';
import { held } from './support/held';
import { forgetLate } from './support/late';

const first: AccountView = sampleCompany().sections.accounts[0]!;
const shop = sampleCompany().sections.projects[0] as ProjectView;
const invented = 'invented-key-for-test';

beforeEach(() => {
  setMotion(false);
  setGuard(0);
  forgetLastClick();
  forgetSent();
  forgetLate();
});

afterEach(() => {
  setGuard(undefined);
  live.stop();
});

const button = (name: string) => page.getByRole('button', { name, exact: true });
const confirm = (name: string) =>
  page.getByRole('alertdialog').getByRole('button', { name, exact: true }).click();
const strip = () => document.querySelector('.strip span')?.textContent ?? '';

test('late_failures_wait_behind_a_broken_part_and_outlast_a_fresh_state', async () => {
  live.start(changedSource());
  await render(Strip);
  await calm();
  live.problem = 'Etwas steht.';
  tellLate({ key: 'one', what: 'Plan nicht freigegeben' }, new Error());
  const told = 'Plan nicht freigegeben: Versuch es noch einmal.';

  await expect.poll(strip).toBe('Etwas steht.');
  await button('Hinweis schließen').click();
  await expect.poll(strip).toBe(told);
  const fresh = live.fresh;
  live.start(changedSource());
  await expect.poll(() => live.fresh).toBeGreaterThan(fresh);
  await expect.poll(strip).toBe(told);
  await button('Hinweis schließen').click();

  await expect.poll(strip).toBe('');
  expect(late.newest).toBeUndefined();
});

const refusal = new CallProblem('refused', 'Gerade nicht.');

// presses, takes the view away and lets the call fail
async function failsUnseen(
  call: string,
  view: () => Promise<{ unmount: () => unknown }>,
  press: () => Promise<unknown>,
): Promise<void> {
  const answer = held<never>();
  live.start(changedSource({}, { [call]: () => answer.promise }));
  const shown = await view();
  await press();
  await shown.unmount();
  answer.fail(refusal);
}

test.for([
  [
    'memory.delete',
    'Notiz „Sprache“ nicht gelöscht',
    () => render(Memory),
    async () => {
      await button('Sprache löschen').click();
      await confirm('Löschen');
    },
  ],
  [
    'memory.save',
    'Notiz „Sprache“ nicht gespeichert',
    () => render(Memory),
    async () => {
      await button('Sprache ändern').click();
      await button('Speichern').click();
    },
  ],
  [
    'projects.pause',
    `${shop.name} nicht angehalten`,
    () => render(Project, { id: shop.id }),
    () => button('Pausieren').click(),
  ],
  [
    'projects.save',
    `Ausliefern für ${shop.name} nicht gespeichert`,
    () => render(Project, { id: shop.id }),
    () => button('Speichern').click(),
  ],
  [
    'accounts.save',
    `Konto „${first.name}“ nicht gespeichert`,
    () => render(Accounts),
    async () => {
      await button(`${first.name} ändern`).click();
      await button('Speichern').click();
    },
  ],
  [
    'settings.save',
    'Warnschwelle nicht gespeichert',
    () => render(Accounts),
    async () => {
      await page.getByLabelText('Warnen ab (Prozent)').fill('70');
      await button('Schwelle speichern').click();
    },
  ],
] as const)('a_failed_%s_is_told_after_its_view_is_gone', async ([call, what, view, press]) => {
  await failsUnseen(call, view, press);

  await expect.poll(() => late.newest?.text).toBe(`${what}: Gerade nicht.`);
  // a late failure is read out, nobody may be looking
  expect(spoken.text.trim()).toBe(`${what}: Gerade nicht.`);
  expect(live.problem).toBeNull();
});

test('a_failed_key_is_told_without_the_words_of_the_host', async () => {
  await failsUnseen(
    'apiKey.set',
    () => render(Accounts),
    async () => {
      await page.getByLabelText('Schlüssel', { exact: true }).fill(invented);
      await button('Schlüssel speichern').click();
    },
  );

  await expect
    .poll(() => late.newest?.text)
    .toBe('API-Schlüssel nicht gespeichert: Gib ihn noch einmal ein.');
});

test('a_refused_limit_is_told_after_its_form_is_gone', async () => {
  const answer = held<object>();
  live.start(changedSource({}, { 'accounts.save': () => answer.promise as never }));
  const view = await render(Accounts);
  await button(`${first.name} ändern`).click();
  await button('Speichern').click();
  await view.unmount();
  const problems = [{ field: 'maxParallel', entry: null, text: 'Höchstens acht.' }];
  answer.give({ problems, needsApply: false });

  await expect
    .poll(() => late.newest?.text)
    .toBe(`Konto „${first.name}“ nicht gespeichert: Höchstens acht.`);
});

test('the_same_thing_done_later_clears_its_failure', async () => {
  await failsUnseen(
    'projects.pause',
    () => render(Project, { id: shop.id }),
    () => button('Pausieren').click(),
  );
  await expect.poll(() => late.newest).toBeDefined();

  live.start(changedSource({}, { 'projects.pause': vi.fn(() => ({})) }));
  forgetLastClick();
  await render(Project, { id: shop.id });
  await button('Pausieren').click();

  await expect.poll(() => late.newest).toBeUndefined();
});
