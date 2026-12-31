import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { cleanup, render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import type { HostPhase } from '../src/api/types.gen';
import { layout } from '../src/frame/layout.svelte';
import { setMotion } from '../src/motion/timing';
import type { Answers } from '../src/sample/answers';
import { emptyCompany, type Company } from '../src/sample/company';
import { sampleSource } from '../src/sample/sampleSource';
import { panel as chat } from '../src/views/chat';
import { panel } from '../src/views/settings';
import { resetSettings } from '../src/views/settings/store.svelte';
import { forgetLastClick } from './support/clicks';
import { calm } from './support/frames';
import { held } from './support/held';
import { mountPlaceholder } from '../src/stage/placeholder/mount';

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  forgetLastClick();
});

afterEach(async () => {
  await cleanup();
  layout.close();
  live.stop();
  resetSettings();
});

function company(phase: HostPhase = 'needsSetup'): Company {
  const sample = emptyCompany();
  const host = sample.sections.host.map((view) => ({ ...view, phase }));
  return { ...sample, sections: { ...sample.sections, host } };
}

function spy<N extends keyof Answers>(of: Company, name: N, answer: Answers[N] = of.calls[name]) {
  const seen = vi.fn(answer as (request: unknown) => unknown);
  of.calls[name] = seen as unknown as Answers[N];
  return seen;
}

async function open(of: Company, panels = [panel]) {
  const source = sampleSource(of);
  // without the place of the test before, so the company is told anew
  live.start({ ...source, follow: (_epoch, _after, ...take) => source.follow(null, 0, ...take) });
  // the company of the test before is still there until the batch arrives
  await expect.poll(() => [...live.section('host').values()]).toEqual(of.sections.host);
  await render(App, { panels, mount: mountPlaceholder });
  await calm();
}

const setup = () => page.getByRole('dialog', { name: 'Einrichtung' });
const heading = (name: string) => setup().getByRole('heading', { level: 2, name, exact: true });
const button = (name: string) => setup().getByRole('button', { name, exact: true });
const field = (name: string) => setup().getByLabelText(name, { exact: true });

test('setup_opens_by_itself_when_needed', async () => {
  await open(company('ready'));
  await expect.element(setup()).not.toBeInTheDocument();
  live.stop();
  await cleanup();

  await open(company());

  await expect.element(heading('Datenbank')).toBeVisible();
  await userEvent.keyboard('{Escape}{Escape}');
  await expect.element(heading('Datenbank')).toBeVisible();
});

test('each_step_checks_before_the_next', async () => {
  const of = company();
  const answer = of.calls['settings.prepare']({} as never);
  let refuse = true;
  spy(of, 'settings.prepare', () =>
    refuse
      ? {
          ...answer,
          saved: false,
          problems: [
            { field: 'database.server', entry: null, text: 'Bitte einen Server angeben.' },
          ],
        }
      : answer,
  );
  let wrong = true;
  const save = spy(of, 'settings.save', () => ({
    problems: wrong
      ? [{ field: 'person.mail', entry: null, text: 'Bitte eine Mail-Adresse.' }]
      : [],
  }));
  const account = spy(of, 'accounts.save');
  await open(of);

  await button('Weiter').click();
  await expect.element(field('Server')).toHaveAccessibleDescription('Bitte einen Server angeben.');
  await expect.element(heading('Datenbank')).toBeVisible();

  refuse = false;
  await button('Weiter').click();
  await expect.element(heading('Du und dieses Gerät')).toBeVisible();

  await button('Weiter').click();
  await expect.element(field('Mail')).toHaveAccessibleDescription('Bitte eine Mail-Adresse.');
  await expect.element(heading('Du und dieses Gerät')).toBeVisible();

  wrong = false;
  await button('Weiter').click();
  await expect.element(heading('Projekte')).toBeVisible();
  expect(save.mock.calls.at(-1)![0]).toMatchObject({ person: null, projects: null });

  await button('Weiter').click();
  await expect.element(heading('Konto')).toBeVisible();

  await button('Weiter').click();
  await expect.element(setup()).toMatchTextContent(/Leg ein Konto an./);
  await field('Name des Kontos').fill('Konto 1');
  await button('Weiter').click();

  await expect.element(setup()).toMatchTextContent(/Fertig. Schreib Helena, was ansteht./);
  expect(account).toHaveBeenCalledWith({
    id: null,
    name: 'Konto 1',
    folder: null,
    maxParallel: null,
  });
  await button('Zu Helena').click();
  await expect.element(setup()).not.toBeInTheDocument();
});

test('going_back_keeps_everything', async () => {
  await open(company());
  await field('Server').fill('db.example.org');
  await button('Weiter').click();
  await field('Name').first().fill('Ada Beispiel');

  await button('Zurück').click();
  await expect.element(field('Server')).toHaveValue('db.example.org');
  await button('Weiter').click();

  await expect.element(field('Name').first()).toHaveValue('Ada Beispiel');
});

test('update_shows_only_the_database', async () => {
  const of = company('needsUpdate');
  const prepare = spy(of, 'settings.prepare');
  await open(of);
  await expect.element(setup()).not.toBeInTheDocument();
  layout.openPanel('settings');

  await expect.element(heading('Datenbank')).toBeVisible();
  await expect.element(button('Weiter')).not.toBeInTheDocument();
  await button('Speichern').click();

  await expect.poll(() => prepare.mock.calls.length).toBe(1);
  await expect.element(button('Jetzt anwenden')).toBeVisible();
});

async function toStep(name: string) {
  const titles = ['Datenbank', 'Du und dieses Gerät', 'Projekte', 'Konto'];
  for (const title of titles.slice(1, titles.indexOf(name) + 1)) {
    await button('Weiter').click();
    await expect.element(heading(title)).toBeVisible();
  }
}

const gone = () => {
  throw new CallProblem('database');
};

test('a_step_says_why_it_cannot_go_on', async () => {
  const of = company();
  const save = spy(of, 'settings.save', gone);
  await open(of);
  await toStep('Du und dieses Gerät');

  await button('Weiter').click();
  await expect.element(setup()).toMatchTextContent(/Nicht gespeichert. Versuch es noch einmal./);
  await expect.element(heading('Du und dieses Gerät')).toBeVisible();

  save.mockImplementation(() => ({
    problems: [{ field: 'device.motion', entry: null, text: 'Das passt nicht.' }],
  }));
  await button('Weiter').click();
  await expect.element(setup()).toMatchTextContent(/Das passt nicht./);

  save.mockImplementation(() => ({ problems: [] }));
  await toStepAfter('Projekte');
  save.mockImplementation(gone);
  await button('Weiter').click();
  await expect.element(setup()).toMatchTextContent(/Nicht gespeichert. Versuch es noch einmal./);
  await expect.element(heading('Projekte')).toBeVisible();
});

async function toStepAfter(name: string) {
  await button('Weiter').click();
  await expect.element(heading(name)).toBeVisible();
}

test('the_setup_waits_for_the_settings', async () => {
  const of = company();
  const answer = of.calls['settings.get'];
  const get = spy(of, 'settings.get', gone);
  await open(of);

  await expect.element(setup()).toMatchTextContent(/Nicht geladen./);
  await expect.element(button('Weiter')).not.toBeInTheDocument();
  await expect.element(field('Server')).not.toBeInTheDocument();

  get.mockImplementation(answer as never);
  await button('Noch einmal laden').click();
  await expect.element(field('Server')).toBeVisible();
  await expect.element(button('Weiter')).toBeVisible();
});

test('a_connection_that_is_not_stored_does_not_go_on', async () => {
  const of = company();
  const answer = of.calls['settings.prepare']({} as never);
  spy(of, 'settings.prepare', () => ({ ...answer, saved: false, message: 'Keine Verbindung.' }));
  await open(of);

  await button('Weiter').click();

  await expect.element(setup()).toMatchTextContent(/Keine Verbindung./);
  await expect.element(button('Weiter')).not.toHaveAttribute('aria-busy');
  await expect.element(heading('Datenbank')).toBeVisible();
});

test('a_problem_at_the_device_holds_the_second_step', async () => {
  const of = company();
  spy(of, 'settings.save', ((request: { device: unknown }) => ({
    problems: request.device
      ? [{ field: 'device.name', entry: null, text: 'Bitte einen Namen eingeben.' }]
      : [],
    needsApply: false,
  })) as never);
  await open(of);
  await toStep('Du und dieses Gerät');

  await button('Weiter').click();

  await expect.element(field('Name dieses Geräts')).toHaveAttribute('aria-invalid', 'true');
  await expect.element(button('Weiter')).not.toHaveAttribute('aria-busy');
  await expect.element(heading('Du und dieses Gerät')).toBeVisible();
});

test('going_back_is_locked_while_a_step_saves', async () => {
  const of = company();
  const answer = held<object>();
  spy(of, 'settings.save', (() => answer.promise) as never);
  await open(of);
  await toStep('Du und dieses Gerät');

  await button('Weiter').click();

  await expect.element(button('Zurück')).toBeDisabled();
  answer.give({ problems: [] });
  await expect.element(heading('Projekte')).toBeVisible();
});

test('one_press_creates_one_account', async () => {
  const of = company();
  const answer = held<object>();
  const account = spy(of, 'accounts.save', (() => answer.promise) as never);
  await open(of);
  await toStep('Konto');
  await field('Name des Kontos').fill('Konto 1');

  await userEvent.keyboard('{Enter}{Enter}');
  await button('Weiter').click();
  answer.give({ problems: [] });

  await expect.element(setup()).toMatchTextContent(/Fertig./);
  expect(account).toHaveBeenCalledOnce();
});

test('one_account_is_enough_for_the_step', async () => {
  const of = company();
  await open(of);
  await toStep('Konto');

  await field('Name des Kontos').fill('Konto 1');
  await button('Neues Konto').click();

  await expect.element(setup()).toMatchTextContent(/Konto 1 ist angelegt/);
  expect(field('Name des Kontos').query()).toBeNull();
  expect(button('Neues Konto').query()).toBeNull();
});

test('an_account_without_a_name_says_so', async () => {
  const of = company();
  const account = spy(of, 'accounts.save');
  await open(of);
  await toStep('Konto');

  await button('Neues Konto').click();

  await expect
    .element(field('Name des Kontos'))
    .toHaveAccessibleDescription('Bitte gib dem Konto einen Namen.');
  expect(account).not.toHaveBeenCalled();
});

test('the_end_leads_to_the_chat_and_back_to_step_one', async () => {
  const of = company();
  await open(of, [panel, chat]);
  await toStep('Konto');
  await field('Name des Kontos').fill('Konto 1');
  await button('Weiter').click();

  await button('Zu Helena').click();

  await expect.element(setup()).not.toBeInTheDocument();
  await expect
    .poll(() => document.activeElement?.closest('[data-part="chat"] [data-write]'))
    .toBeTruthy();

  const sheet = page.getByRole('region', { name: 'Einstellungen' });
  await expect.element(sheet).not.toBeInTheDocument();
  layout.openPanel('settings');
  await expect.element(heading('Datenbank')).toBeVisible();
});

test('a_change_while_the_step_saves_says_so', async () => {
  const of = company();
  const answer = of.calls['settings.prepare']({} as never);
  const late = held<typeof answer>();
  spy(of, 'settings.prepare', (() => late.promise) as never);
  await open(of);
  await button('Weiter').click();
  await field('Server').fill('other.example.org');

  late.give(answer);

  await expect
    .element(setup())
    .toMatchTextContent(/Du hast inzwischen etwas geändert. Drück noch einmal auf Weiter./);
  await expect.element(heading('Datenbank')).toBeVisible();
});

test('going_on_while_setting_up_sends_once', async () => {
  const of = company();
  const answer = of.calls['settings.connect']({} as never);
  spy(of, 'settings.connect', () => ({ ...answer, tablesReady: false, saved: false }));
  const late = held<typeof answer>();
  const prepare = spy(of, 'settings.prepare', (() => late.promise) as never);
  await open(of);
  await button('Prüfen').click();
  await expect.element(setup()).toMatchTextContent(/leer. Weiter richtet sie ein./);
  expect(button('Jetzt einrichten').query()).toBeNull();
  await button('Weiter').click();
  // it is busy now, a hurried second press comes anyway
  (button('Weiter').element() as HTMLElement).click();

  await calm();
  expect(prepare).toHaveBeenCalledOnce();
  late.give(answer);
});

test('confirming_and_going_on_save_once', async () => {
  const of = company();
  await open(of);
  await toStep('Projekte');
  const answer = held<object>();
  const save = spy(of, 'settings.save', (() => answer.promise) as never);

  await button('Bestätigen').click();
  await button('Weiter').click();

  await calm();
  expect(save).toHaveBeenCalledOnce();
  answer.fail(new CallProblem('database'));
  await expect.element(setup()).toMatchTextContent(/Sieh die Sperrwörter durch/);
  await expect.element(heading('Projekte')).toBeVisible();
});

test('the_first_step_says_what_this_is', async () => {
  await open(company());

  await expect.element(setup()).toMatchTextContent(/in vier kurzen Schritten/);
});

test('the_first_start_leaves_out_keys_and_warning_mark', async () => {
  await open(company());
  await toStep('Du und dieses Gerät');

  await expect.element(setup()).not.toMatchTextContent(/Warnen ab/);
  await expect.element(setup()).not.toMatchTextContent(/Tasten|Esc/);
});

test('a_close_that_arrives_after_the_setup_has_gone_is_harmless', async () => {
  const failed = vi.fn((event: ErrorEvent) => event.preventDefault());
  await open(company());
  const dialog = setup().element();
  await cleanup();
  window.addEventListener('error', failed);

  // the browser sends it later than it closes the dialog
  dialog.dispatchEvent(new Event('close'));
  window.removeEventListener('error', failed);

  expect(failed).not.toHaveBeenCalled();
});
