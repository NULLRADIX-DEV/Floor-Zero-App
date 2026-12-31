import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import type { AccountView, SettingsDraft } from '../src/api/types.gen';
import '../src/look/base.css';
import { sampleCompany } from '../src/sample/company';
import { panel } from '../src/views/accounts';
import Accounts from '../src/views/accounts/Accounts.svelte';
import { forgetLastClick, setGuard } from './support/clicks';
import { changedSource } from './support/company';
import { held } from './support/held';

const invented = 'invented-key-for-test';
const first: AccountView = sampleCompany().sections.accounts[0]!;
const saved = () => ({ problems: [], needsApply: false });

beforeEach(() => {
  setGuard(0);
  forgetLastClick();
});

afterEach(() => {
  setGuard(undefined);
  live.stop();
  vi.restoreAllMocks();
});

async function open(accounts: [AccountView] | [], calls: Parameters<typeof changedSource>[1] = {}) {
  live.start(changedSource({ accounts }, calls));
  await render(Accounts);
  if (accounts.length > 0)
    await expect.element(page.getByRole('heading', { name: accounts[0]!.name })).toBeVisible();
}

const button = (name: string | RegExp) => page.getByRole('button', { name });
const shown = () => document.body.textContent!.replace(/\s+/g, ' ');
const everywhere = () =>
  document.body.innerHTML + [...document.querySelectorAll('input')].map((i) => i.value).join();

test('nothing_measured_is_not_zero', async () => {
  const windows = [{ name: '5 Stunden', used: null, resetsAt: null }];
  await open([{ ...first, stage: 'unmeasured', windows }]);

  expect(shown()).toContain('5 Stunden noch nichts gemessen');
  expect(shown()).not.toContain('0 %');
});

test('full_account_says_until_when', async () => {
  const freeAt = new Date(new Date().setHours(16, 0, 0, 0)).toISOString();
  await open([{ ...first, stage: 'full', freeAt }]);

  expect(shown()).toContain('voll bis 16:00');
  expect(shown()).toContain('Die Arbeit pausiert, bis das Limit zurückgesetzt ist.');
});

test('an_account_with_room_says_nothing_about_a_pause', async () => {
  await open([first]);

  expect(shown()).not.toContain('pausiert');
});

test('missing_sign_in_shows_the_command', async () => {
  await open([{ ...first, stage: 'signInNeeded' }]);

  await expect.element(page.getByText('claude auth login')).toBeVisible();
  await expect.element(button('Kopieren')).toBeVisible();
  expect(shown()).toContain('In PowerShell einfügen. Anmelden tust du dich selbst.');
  expect(panel.badge!()).toBe(true);
});

test('unusable_account_shows_its_reason_and_no_command', async () => {
  await open([{ ...first, stage: 'unusable', reason: 'Der Ordner fehlt.' }]);

  expect(shown()).toContain('Der Ordner fehlt.');
  expect(shown()).not.toContain('claude auth login');
});

test('account_over_the_mark_gets_a_dot', async () => {
  await open([{ ...first, warns: true }]);

  expect(panel.badge!()).toBe(true);
});

test('quiet_account_shows_no_dot', async () => {
  await open([first]);

  expect(panel.badge!()).toBe(false);
});

test('forecast_shows_when_there_is_one', async () => {
  await open([{ ...first, forecast: 'Reicht voraussichtlich bis 15:10.' }]);

  await expect.element(page.getByText('Reicht voraussichtlich bis 15:10.')).toBeVisible();
});

test('forecast_is_hidden_without_one', async () => {
  await open([{ ...first, forecast: null }]);

  expect(document.querySelector('[data-forecast]')).toBeNull();
});

test('api_key_is_never_shown_again', async () => {
  const set = vi.fn(() => ({}));
  const logged = (['log', 'info', 'warn', 'error', 'debug'] as const).map((kind) =>
    vi.spyOn(console, kind),
  );
  await open([first], { 'apiKey.set': set });
  const field = page.getByLabelText('Schlüssel', { exact: true });

  await field.fill(invented);
  await button('Schlüssel speichern').click();

  await expect.element(field).toHaveValue('gespeichert');
  expect(set).toHaveBeenCalledWith({ value: invented });
  expect(everywhere()).not.toContain(invented);
  expect(JSON.stringify(logged.map((spy) => spy.mock.calls))).not.toContain(invented);
  expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain(invented);
});

test('failed_key_is_not_kept_either', async () => {
  await open([first], {
    'apiKey.set': () => {
      throw new CallProblem('refused', `Abgelehnt: ${invented}`);
    },
  });
  const field = page.getByLabelText('Schlüssel', { exact: true });

  await field.fill(invented);
  await userEvent.keyboard('{Enter}');

  await expect.element(page.getByRole('alert')).toBeVisible();
  expect(shown()).toContain('Nicht gespeichert.');
  await expect.element(field).toHaveValue('');
  expect(everywhere()).not.toContain(invented);
});

test('a_new_account_leaves_folder_and_limit_open', async () => {
  const save = vi.fn(saved);
  await open([], { 'accounts.save': save });
  await button('Neues Konto').click();
  await page.getByLabelText('Name').fill('Konto 1');
  await button('Speichern').click();

  await expect
    .poll(() => save.mock.calls)
    .toEqual([[{ id: null, name: 'Konto 1', folder: null, maxParallel: null }]]);
});

test('a_second_account_is_not_offered', async () => {
  await open([first]);

  expect(button('Neues Konto').query()).toBeNull();
  expect(button('Konto entfernen').query()).toBeNull();
});

test('mark_is_saved_with_the_whole_device_group', async () => {
  const save = vi.fn((_: SettingsDraft) => ({ problems: [], needsApply: true }));
  await open([first], { 'settings.save': save });
  await page.getByLabelText('Warnen ab (Prozent)').fill('70');
  await button('Schwelle speichern').click();

  const { device } = sampleCompany().calls['settings.get']({});
  await expect
    .poll(() => save.mock.calls[0]?.[0])
    .toEqual({
      person: null,
      projects: null,
      company: null,
      device: { ...device, warnAt: 70 },
    });
  await expect.element(button('Jetzt anwenden')).toBeVisible();
});

test('usage_lists_orders_and_the_sum', async () => {
  const overview = () => ({
    totalUsd: 3.5,
    orders: [{ label: 'Summe einer CSV-Spalte ausgeben', costUsd: 1.25 }],
  });
  await open([first], { 'usage.overview': overview });

  await expect.poll(shown).toContain('Summe einer CSV-Spalte ausgeben');
  expect(shown()).toContain('Verbrauch der letzten 30 Tage (Rechenwert, keine Rechnung)');
  expect(shown()).toContain('3,50');
  expect(shown()).toContain('1,25');
});

test('the_sum_is_the_one_of_the_host', async () => {
  const overview = () => ({
    totalUsd: 7.5,
    orders: [
      { label: 'Eins', costUsd: 3.25 },
      { label: 'Zwei', costUsd: 1 },
    ],
  });
  await open([first], { 'usage.overview': overview });

  await expect.poll(shown).toContain('Zusammen 7,50 $');
});

test('a_mark_typed_during_saving_stays_unsaved', async () => {
  const answer = held<ReturnType<typeof saved>>();
  const save = vi.fn(() => answer.promise as never);
  await open([first], { 'settings.save': save });
  const field = page.getByLabelText('Warnen ab (Prozent)');
  await field.fill('70');
  await button('Schwelle speichern').click();
  await expect.poll(() => save.mock.calls).toHaveLength(1);
  await field.fill('60');
  answer.give(saved());

  await expect.element(button('Schwelle speichern')).not.toHaveAttribute('aria-busy');
  await expect.element(field).toHaveValue('60');
});

test('a_saving_account_form_cannot_be_left', async () => {
  const answer = held<ReturnType<typeof saved>>();
  await open([first], { 'accounts.save': () => answer.promise as never });
  await button('Konto 1 ändern').click();
  await button('Speichern').click();

  await expect.element(button('Abbrechen')).toBeDisabled();
  answer.give(saved());
  await expect.element(button('Konto 1 ändern')).toBeVisible();
});

test('removing_the_key_reaches_the_host', async () => {
  const remove = vi.fn(() => ({}));
  await open([first], { 'apiKey.remove': remove });
  await page.getByLabelText('Schlüssel', { exact: true }).fill(invented);
  await button('Schlüssel speichern').click();
  await button('Schlüssel entfernen').click();
  expect(remove).not.toHaveBeenCalled();

  await page.getByRole('alertdialog').getByRole('button', { name: 'Entfernen' }).click();

  await expect.poll(() => remove.mock.calls).toEqual([[{}]]);
  await expect.poll(shown).toContain('Nicht hinterlegt');
});

test('a_second_key_typed_during_saving_stays', async () => {
  const answer = held<object>();
  await open([first], { 'apiKey.set': () => answer.promise as never });
  const field = page.getByLabelText('Schlüssel', { exact: true });
  await field.fill(invented);
  await button('Schlüssel speichern').click();
  await field.fill('second-key-for-test');
  answer.give({});

  await expect.poll(shown).toContain('Hinterlegt.');
  await expect.element(field).toHaveValue('second-key-for-test');
});

test('no_account_yet_says_what_to_do', async () => {
  await open([]);

  await expect.poll(shown).toContain('Leg ein Claude-Konto an.');
});

test('nothing_loaded_is_not_no_account', async () => {
  const host = sampleCompany().sections.host[0]!;
  live.start(changedSource({ accounts: [], host: [{ ...host, phase: 'noDatabase' }] }));
  await render(Accounts);

  await expect.element(page.getByText('Noch nichts geladen.')).toBeVisible();
  expect(button('Neues Konto').query()).toBeNull();
});

test('an_unanswered_key_says_nobody_knows', async () => {
  await open([first], {
    'apiKey.set': () => {
      throw new CallProblem('offline');
    },
  });

  await page.getByLabelText('Schlüssel', { exact: true }).fill(invented);
  await userEvent.keyboard('{Enter}');

  await expect
    .element(page.getByRole('alert'))
    .toMatchTextContent('Ob der Schlüssel gespeichert ist, ist nicht bekannt.');
  expect(shown()).not.toContain('Nicht gespeichert.');
});

test('applying_runs_once_and_outlives_the_sheet', async () => {
  const apply = vi.fn(() => new Promise<never>(() => {}));
  const source = changedSource(
    { accounts: [first] },
    { 'settings.save': () => ({ problems: [], needsApply: true }) },
  );
  const call = source.call;
  source.call = ((name, request) =>
    name === 'settings.apply' ? apply() : call(name, request)) as typeof call;
  live.start(source);
  const sheet = await render(Accounts);
  await page.getByLabelText('Warnen ab (Prozent)').fill('70');
  await button('Schwelle speichern').click();
  await sheet.unmount();

  await render(Accounts);
  await button('Jetzt anwenden').click();
  await expect.element(button('Jetzt anwenden')).toHaveAttribute('aria-busy', 'true');
  (button('Jetzt anwenden').element() as HTMLElement).click();

  expect(apply).toHaveBeenCalledOnce();
});

test('a_missing_sign_in_is_said_once', async () => {
  await open([{ ...first, stage: 'signInNeeded' }]);

  expect(shown().match(/Anmeldung fehlt/g)).toHaveLength(1);
});

test('the_form_of_a_new_account_comes_into_view', async () => {
  await page.viewport(640, 400);
  await open([]);
  await button('Neues Konto').click();

  await expect.element(button('Speichern')).toBeInViewport();
  await expect.element(page.getByLabelText('Name')).toHaveFocus();
  await expect
    .element(page.getByLabelText('Wie viele höchstens gleichzeitig darauf arbeiten'))
    .toBeVisible();
});

test('escape_closes_only_the_form_and_the_focus_returns', async () => {
  await open([first]);
  const outside = vi.fn();
  document.body.addEventListener('keydown', outside);
  await button('Konto 1 ändern').click();
  await userEvent.keyboard(' neu{Escape}');

  await expect.element(button('Speichern')).not.toBeInTheDocument();
  await expect.element(button('Konto 1 ändern')).toHaveFocus();
  expect(outside.mock.calls.filter(([event]) => event.key === 'Escape')).toHaveLength(0);
  document.body.removeEventListener('keydown', outside);
});

test('after_saving_the_focus_returns', async () => {
  await open([first], { 'accounts.save': saved });
  await button('Konto 1 ändern').click();
  await button('Speichern').click();

  await expect.element(button('Konto 1 ändern')).toHaveFocus();
});

test('a_cancelled_new_account_gives_the_focus_back', async () => {
  await open([]);
  await button('Neues Konto').click();
  await button('Abbrechen').click();

  await expect.element(button('Neues Konto')).toBeVisible();
  expect(document.activeElement).toBe(document.querySelector('.accounts'));
});

test('a_failed_save_says_what_did_not_happen', async () => {
  await open([first], {
    'accounts.save': () => {
      throw new CallProblem('failed');
    },
  });
  await button('Konto 1 ändern').click();
  await button('Speichern').click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Nicht gespeichert. Versuch es noch einmal.');
});

test('the_limit_of_an_account_is_sent', async () => {
  const save = vi.fn(saved);
  await open([first], { 'accounts.save': save });
  await button('Konto 1 ändern').click();
  await page.getByRole('textbox', { name: /höchstens gleichzeitig/ }).fill('3');
  await button('Speichern').click();

  await expect.poll(() => save.mock.calls[0]).toMatchObject([{ id: first.id, maxParallel: 3 }]);
});

test('the_mark_is_saved_over_what_the_host_has_now', async () => {
  const get = sampleCompany().calls['settings.get'];
  let name = 'alt';
  const save = vi.fn((_: SettingsDraft) => ({ problems: [], needsApply: false }));
  const now = () => {
    const view = get({});
    return { ...view, device: { ...view.device, name } };
  };
  await open([first], { 'settings.get': now, 'settings.save': save });
  await expect.element(page.getByLabelText('Warnen ab (Prozent)')).toBeVisible();

  name = 'neu';
  await page.getByLabelText('Warnen ab (Prozent)').fill('70');
  await button('Schwelle speichern').click();

  await expect.poll(() => save.mock.calls[0]?.[0]?.device).toMatchObject({ name: 'neu' });
});

test('a_mark_typed_with_a_zero_in_front_counts_as_saved', async () => {
  await open([first], { 'settings.save': saved });
  await page.getByLabelText('Warnen ab (Prozent)').fill('070');
  await button('Schwelle speichern').click();

  await expect.element(button('Schwelle speichern')).not.toBeInTheDocument();
});

test('a_slow_removal_of_the_key_shows', async () => {
  await open([first], { 'apiKey.remove': () => held<object>().promise as never });
  await page.getByLabelText('Schlüssel', { exact: true }).fill(invented);
  await button('Schlüssel speichern').click();
  await button('Schlüssel entfernen').click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Entfernen' }).click();

  await expect.element(button('Schlüssel entfernen')).toHaveAttribute('aria-busy', 'true');
});
