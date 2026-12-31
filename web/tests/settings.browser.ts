import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../src/App.svelte';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import { keys } from '../src/frame/keys';
import { layout } from '../src/frame/layout.svelte';
import { setMotion, timing } from '../src/motion/timing';
import type { Answers } from '../src/sample/answers';
import { sampleCompany, type Company } from '../src/sample/company';
import { sampleSource } from '../src/sample/sampleSource';
import Accounts from '../src/views/accounts/Accounts.svelte';
import { panel } from '../src/views/settings';
import { resetSettings, settings } from '../src/views/settings/store.svelte';
import { forgetLastClick } from './support/clicks';
import { calm } from './support/frames';
import { held } from './support/held';
import { mountPlaceholder } from '../src/stage/placeholder/mount';

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  forgetLastClick();
});

afterEach(() => {
  layout.close();
  live.stop();
  resetSettings();
  vi.restoreAllMocks();
});

function company(change: (company: Company) => void = () => {}) {
  const sample = sampleCompany();
  change(sample);
  return sample;
}

function spy<N extends keyof Answers>(of: Company, name: N, answer: Answers[N] = of.calls[name]) {
  const seen = vi.fn(answer as (request: unknown) => unknown);
  of.calls[name] = seen as unknown as Answers[N];
  return seen;
}

// without the place of the test before, so the company is told anew
function start(of: Company) {
  const source = sampleSource(of);
  live.start({ ...source, follow: (_epoch, _after, ...take) => source.follow(null, 0, ...take) });
}

async function open(of: Company = company()) {
  start(of);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openPanel('settings');
  await calm();
}

const group = (name: string) => page.getByRole('region', { name, exact: true });
const inGroup = (name: string, field: string) => group(name).getByLabelText(field, { exact: true });
const press = (name: string, button: string) =>
  group(name).getByRole('button', { name: button, exact: true }).click();

test('each_group_saves_alone', async () => {
  const of = company();
  const save = spy(of, 'settings.save');
  await open(of);
  await inGroup('Änderungen im Namen von', 'Name').fill('Ada Beispiel');
  await inGroup('Firma', 'Budget je Thema in Dollar').fill('7,5');

  await press('Änderungen im Namen von', 'Speichern');

  await expect
    .poll(() => save.mock.calls)
    .toEqual([
      [
        {
          person: { name: 'Ada Beispiel', mail: 'ada@example.org' },
          projects: null,
          company: null,
          device: null,
        },
      ],
    ]);
  await expect
    .element(page.getByText('Damit es gilt, hält Floor Zero kurz an', { exact: false }))
    .toBeVisible();

  layout.closeSheet();
  await calm();
  layout.openPanel('settings');

  await expect.element(inGroup('Firma', 'Budget je Thema in Dollar')).toHaveValue('7,5');
  const apply = spy(of, 'settings.apply');
  await page.getByRole('button', { name: 'Jetzt anwenden' }).click();
  await expect.poll(() => apply.mock.calls.length).toBe(1);
});

test('password_is_never_shown', async () => {
  const of = company();
  const prepare = spy(of, 'settings.prepare');
  const log = vi.spyOn(console, 'log');
  await open(of);
  const secret = 'invented-pass-123';

  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('gespeichert');
  await inGroup('Datenbank', 'Server').fill('other.example.org');
  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('');
  await inGroup('Datenbank', 'Passwort').fill(secret);
  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveAttribute('type', 'password');
  await inGroup('Datenbank', 'Benutzer').fill('other');
  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('');
  await inGroup('Datenbank', 'Passwort').fill(secret);
  await press('Datenbank', 'Speichern');

  await expect.poll(() => prepare.mock.calls[0]?.[0]).toMatchObject({ password: secret });
  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('gespeichert');
  expect(document.body.innerHTML).not.toContain(secret);
  expect(log).not.toHaveBeenCalled();

  await press('Datenbank', 'Passwort ändern');
  await inGroup('Datenbank', 'Passwort').fill(secret);
  layout.closeSheet();
  await expect.element(group('Datenbank')).not.toBeInTheDocument();
  layout.openPanel('settings');

  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('gespeichert');
});

test('error_stands_at_its_field', async () => {
  const of = company();
  spy(of, 'settings.save', () => ({
    problems: [
      { field: 'projects.folders', entry: 0, text: 'Bitte einen vollständigen Pfad angeben.' },
    ],
  }));
  await open(of);
  await inGroup('Projekte', 'Ordner mit Projekten 1').fill('work');

  await press('Projekte', 'Speichern');

  const line = inGroup('Projekte', 'Ordner mit Projekten 1');
  await expect.element(line).toHaveAttribute('aria-invalid', 'true');
  await expect.element(line).toHaveAccessibleDescription('Bitte einen vollständigen Pfad angeben.');
});

test('unconfirmed_words_stay_unconfirmed_until_confirmed', async () => {
  const of = company();
  const view = of.calls['settings.get']({});
  of.calls['settings.get'] = () => ({
    ...view,
    projects: { ...view.projects, blockedWords: null },
  });
  const save = spy(of, 'settings.save');
  await open(of);
  await expect.element(group('Projekte')).toMatchTextContent(/Sieh die Sperrwörter durch/);
  await inGroup('Projekte', 'Ordner mit Projekten 1').fill('C:\\work\\docs');

  await press('Projekte', 'Speichern');
  await expect
    .poll(() => save.mock.calls[0]?.[0])
    .toMatchObject({
      projects: { blockedWords: null },
    });
  await press('Projekte', 'Bestätigen');

  await expect
    .poll(() => save.mock.calls[1]?.[0])
    .toMatchObject({ projects: { blockedWords: [] } });
  await expect.element(group('Projekte')).not.toMatchTextContent(/Sieh die Sperrwörter durch/);
});

test('database_offers_setup_and_companies', async () => {
  const of = company();
  const answer = of.calls['settings.connect']({} as never);
  spy(of, 'settings.connect', () => ({
    ...answer,
    tablesReady: false,
    saved: false,
    companies: [
      { id: 'one', name: 'Acme' },
      { id: 'two', name: 'Example' },
    ],
  }));
  const prepare = spy(of, 'settings.prepare');
  await open(of);

  await press('Datenbank', 'Prüfen');
  await expect
    .element(group('Datenbank'))
    .toMatchTextContent(/Die Datenbank ist noch leer oder älter./);
  expect(prepare).not.toHaveBeenCalled();
  await group('Datenbank').getByLabelText('Example').click();
  await press('Datenbank', 'Jetzt einrichten');

  await expect.poll(() => prepare.mock.calls[0]?.[0]).toMatchObject({ companyId: 'two' });
});

test('budget_without_a_database_says_why', async () => {
  const of = company();
  const view = of.calls['settings.get']({});
  of.calls['settings.get'] = () => ({ ...view, company: null });
  await open(of);

  await expect
    .element(page.getByText('Das Budget steht in der Datenbank, sie antwortet gerade nicht.'))
    .toBeVisible();
  await expect.element(group('Firma')).not.toBeInTheDocument();
});

test('motion_switch_works_at_once', async () => {
  const of = company();
  const motion = spy(of, 'settings.motion');
  await open(of);
  setMotion(true);

  await group('Dieses Gerät').getByRole('switch', { name: 'Bewegung' }).click();

  expect(timing().move).toBe(0);
  await expect.poll(() => motion.mock.calls).toEqual([[{ on: false }]]);
});

test('system_without_motion_gets_a_hint', async () => {
  const real = window.matchMedia.bind(window);
  vi.spyOn(window, 'matchMedia').mockImplementation((query) =>
    query.includes('reduced-motion')
      ? (Object.assign(new EventTarget(), { matches: true, media: query }) as MediaQueryList)
      : real(query),
  );
  await open();

  await expect
    .element(page.getByText('Dein Windows hat Animationen aus. Floor Zero zeigt sie trotzdem.'))
    .toBeVisible();
  for (const { name } of keys)
    await expect.element(group('Tasten')).toMatchTextContent(new RegExp(name));
});

test('revoked_permission_disappears', async () => {
  const of = company();
  const revoke = spy(of, 'approvals.revoke');
  await open(of);
  await expect.element(group('Dauerhafte Erlaubnisse')).toMatchTextContent(/dotnet test/);

  await press('Dauerhafte Erlaubnisse', 'dotnet test entziehen');

  await expect.element(group('Dauerhafte Erlaubnisse')).not.toMatchTextContent(/dotnet test/);
  expect(revoke).toHaveBeenCalledOnce();
});

test('left_out_tools_say_why', async () => {
  const of = company();
  spy(of, 'profile.sync', () => ({
    taken: ['Dokumentensuche'],
    leftOut: [{ name: 'Postfach', reason: 'Gesperrt durch ein Sperrwort.' }],
  }));
  await open(of);
  const tools = group('Werkzeuge aus deinem Claude');
  await expect.element(tools).toMatchTextContent(/Braucht eine eigene Anmeldung./);

  await press('Werkzeuge aus deinem Claude', 'Neu abgleichen');

  await expect.element(tools).toMatchTextContent(/Postfach/);
  await expect.element(tools).toMatchTextContent(/Gesperrt durch ein Sperrwort./);
});

const personGroup = 'Änderungen im Namen von';
const budgetField = () => inGroup('Firma', 'Budget je Thema in Dollar');
const saveButton = (name: string) =>
  group(name).getByRole('button', { name: 'Speichern', exact: true });
const applyHint = () => page.getByText('Damit es gilt, hält Floor Zero kurz an', { exact: false });

test('a_late_load_does_not_undo_a_save', async () => {
  const of = company();
  const first = of.calls['settings.get']({});
  const old = held<typeof first>();
  const fresh = {
    ...first,
    person: { ...first.person, name: 'Ada Beispiel' },
  };
  await open(of);
  layout.closeSheet();
  await expect.element(group(personGroup)).not.toBeInTheDocument();
  const get = spy(of, 'settings.get', (() => old.promise) as never);
  layout.openPanel('settings');
  await expect.poll(() => get.mock.calls.length).toBe(1);
  await inGroup(personGroup, 'Name').fill('Ada Beispiel');
  await press(personGroup, 'Speichern');
  await expect.element(group(personGroup).getByText('Gespeichert')).toBeVisible();
  of.calls['settings.get'] = () => fresh;

  old.give(first);
  await calm();

  await expect.element(inGroup(personGroup, 'Name')).toHaveValue('Ada Beispiel');
  await expect.element(saveButton(personGroup)).toBeDisabled();
});

test('what_is_saved_while_applying_still_waits', async () => {
  const of = company();
  const applied = held<object>();
  spy(of, 'settings.apply', (() => applied.promise) as never);
  await open(of);
  await inGroup(personGroup, 'Name').fill('Ada Beispiel');
  await press(personGroup, 'Speichern');
  await page.getByRole('button', { name: 'Jetzt anwenden' }).click();
  await inGroup('Dieses Gerät', 'Name dieses Geräts').fill('Werkbank');
  await press('Dieses Gerät', 'Speichern');
  await expect.element(group('Dieses Gerät').getByText('Gespeichert')).toBeVisible();

  applied.give({});
  await expect
    .element(page.getByRole('button', { name: 'Jetzt anwenden' }))
    .not.toHaveAttribute('aria-busy');
  await calm();

  await expect.element(applyHint()).toBeVisible();
});

test('a_failed_apply_keeps_the_hint', async () => {
  const of = company();
  spy(of, 'settings.apply', () => {
    throw new CallProblem('failed');
  });
  await open(of);
  await inGroup(personGroup, 'Name').fill('Ada Beispiel');
  await press(personGroup, 'Speichern');

  await page.getByRole('button', { name: 'Jetzt anwenden' }).click();

  await expect.element(page.getByText('Nicht angepasst. Versuch es noch einmal.')).toBeVisible();
  await expect.element(applyHint()).toBeVisible();
});

test('what_is_typed_while_saving_is_not_saved', async () => {
  const of = company();
  const answer = held<object>();
  spy(of, 'settings.save', (() => answer.promise) as never);
  await open(of);
  await inGroup(personGroup, 'Name').fill('Bea');
  await press(personGroup, 'Speichern');
  await inGroup(personGroup, 'Name').fill('Bea Beispiel');

  answer.give({ problems: [] });

  await expect.element(saveButton(personGroup)).not.toHaveAttribute('aria-busy');
  await expect.element(saveButton(personGroup)).toBeEnabled();
  await expect.element(group(personGroup).getByText('Gespeichert')).not.toBeInTheDocument();
});

test('budget_is_read_the_german_way', async () => {
  const of = company();
  const save = spy(of, 'settings.save');
  await open(of);

  for (const unclear of ['1.000', '0x10', '1e3', 'Infinity', '7,555', '0', '']) {
    await budgetField().fill(unclear);
    await press('Firma', 'Speichern');
    await expect
      .element(budgetField())
      .toHaveAccessibleDescription(/ohne Tausenderpunkt.*zum Beispiel/);
  }
  expect(save).not.toHaveBeenCalled();

  await budgetField().fill('1000,50');
  await press('Firma', 'Speichern');
  await expect
    .poll(() => save.mock.calls[0]?.[0])
    .toMatchObject({ company: { topicBudgetUsd: 1000.5 } });
});

test('a_check_of_another_server_says_nothing', async () => {
  const of = company();
  const answer = of.calls['settings.connect']({} as never);
  const late = held<typeof answer>();
  spy(of, 'settings.connect', (() => late.promise) as never);
  await open(of);
  await press('Datenbank', 'Prüfen');
  await inGroup('Datenbank', 'Server').fill('other.example.org');

  late.give({ ...answer, tablesReady: false, saved: false });
  await calm();

  await expect.element(group('Datenbank')).not.toMatchTextContent(/Verbunden.|noch leer/);
  await expect
    .element(group('Datenbank').getByRole('button', { name: 'Speichern', exact: true }))
    .toBeVisible();
});

test('a_server_changed_while_saving_needs_the_password_again', async () => {
  const of = company();
  const answer = of.calls['settings.prepare']({} as never);
  const late = held<typeof answer>();
  const prepare = spy(of, 'settings.prepare', (() => late.promise) as never);
  await open(of);
  await inGroup('Datenbank', 'Datenbankname').fill('other');
  await press('Datenbank', 'Speichern');
  await inGroup('Datenbank', 'Server').fill('other.example.org');
  await inGroup('Datenbank', 'Passwort').fill('typed-for-other');

  late.give(answer);

  await expect.element(applyHint()).toBeVisible();
  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('typed-for-other');
  await press('Datenbank', 'Speichern');
  await expect
    .poll(() => prepare.mock.calls[1]?.[0])
    .toMatchObject({ server: 'other.example.org', password: 'typed-for-other' });
});

test('the_company_goes_with_the_server', async () => {
  const of = company();
  const answer = of.calls['settings.connect']({} as never);
  spy(of, 'settings.connect', () => ({
    ...answer,
    companies: [
      { id: 'one', name: 'Acme' },
      { id: 'two', name: 'Example' },
    ],
  }));
  const prepare = spy(of, 'settings.prepare');
  await open(of);
  await press('Datenbank', 'Prüfen');
  await group('Datenbank').getByLabelText('Example').click();

  await inGroup('Datenbank', 'Server').fill('other.example.org');
  await press('Datenbank', 'Speichern');

  await expect.poll(() => prepare.mock.calls[0]?.[0]).toMatchObject({ companyId: null });
});

test('check_and_save_do_not_run_at_once', async () => {
  const of = company();
  const answer = of.calls['settings.connect']({} as never);
  const late = held<typeof answer>();
  spy(of, 'settings.connect', (() => late.promise) as never);
  const prepare = spy(of, 'settings.prepare');
  await open(of);
  const save = group('Datenbank').getByRole('button', { name: 'Speichern', exact: true });

  await inGroup('Datenbank', 'Datenbankname').fill('other');
  await press('Datenbank', 'Prüfen');

  await expect.element(save).toBeDisabled();
  expect(prepare).not.toHaveBeenCalled();
  late.give(answer);
  await expect.element(save).toBeEnabled();
});

test('tools_with_the_same_name_both_show', async () => {
  const of = company();
  spy(of, 'profile.sync', () => ({
    taken: ['Suche', 'Suche'],
    leftOut: [
      { name: 'Post', reason: 'Skill gesperrt.' },
      { name: 'Post', reason: 'Server gesperrt.' },
    ],
  }));
  await open(of);
  const tools = group('Werkzeuge aus deinem Claude');

  await press('Werkzeuge aus deinem Claude', 'Neu abgleichen');

  await expect.element(tools).toMatchTextContent(/Skill gesperrt.*Server gesperrt/);
  await expect.element(group('Dauerhafte Erlaubnisse')).toBeVisible();
});

test('a_later_failed_load_keeps_the_groups', async () => {
  const of = company();
  await open(of);
  await inGroup('Datenbank', 'Server').fill('other.example.org');
  await inGroup('Datenbank', 'Passwort').fill('typed');
  spy(of, 'settings.get', () => {
    throw new CallProblem('database');
  });

  await settings.load();

  await expect.element(page.getByText('Nicht geladen.')).toBeVisible();
  await expect.element(page.getByRole('button', { name: 'Noch einmal laden' })).toBeVisible();
  await expect.element(inGroup('Datenbank', 'Passwort')).toHaveValue('typed');
});

test('motion_hint_only_while_motion_is_on', async () => {
  const real = window.matchMedia.bind(window);
  vi.spyOn(window, 'matchMedia').mockImplementation((query) =>
    query.includes('reduced-motion')
      ? (Object.assign(new EventTarget(), { matches: true, media: query }) as MediaQueryList)
      : real(query),
  );
  await open();
  const hint = page.getByText('Floor Zero zeigt sie trotzdem.', { exact: false });
  await expect.element(hint).toBeVisible();

  await group('Dieses Gerät').getByRole('switch', { name: 'Bewegung' }).click();

  await expect.element(hint).not.toBeInTheDocument();
});

test('revoking_is_sent_once_and_keeps_the_focus', async () => {
  const of = company();
  const gone = held<object>();
  const revoke = spy(of, 'approvals.revoke', (() => gone.promise) as never);
  spy(of, 'approvals.standing', () => ({
    items: [
      { id: 'one', name: 'dotnet test', since: '2026-01-01T09:00:00Z' },
      { id: 'two', name: 'npm test', since: '2026-01-01T09:00:00Z' },
    ],
  }));
  await open(of);
  const first = group('Dauerhafte Erlaubnisse').getByRole('button', {
    name: 'dotnet test entziehen',
  });

  await first.click();
  await expect.element(first).toHaveAttribute('aria-busy', 'true');
  (first.element() as HTMLElement).click();
  gone.give({});

  await expect
    .element(group('Dauerhafte Erlaubnisse').getByRole('button', { name: 'npm test entziehen' }))
    .toHaveFocus();
  expect(revoke).toHaveBeenCalledOnce();
});

const password = () => inGroup('Datenbank', 'Passwort');
const serverField = () => inGroup('Datenbank', 'Server');
const connected = () => group('Datenbank').getByText('Verbunden.');

async function typePassword(secret: string) {
  await press('Datenbank', 'Passwort ändern');
  await password().fill(secret);
}

function storedOn(of: Company, server: string) {
  const view = of.calls['settings.get']({});
  return { ...view, database: { ...view.database, server } };
}

function withTwoCompanies(of: Company) {
  const answer = of.calls['settings.connect']({} as never);
  spy(of, 'settings.connect', () => ({
    ...answer,
    companies: [
      { id: 'one', name: 'Acme' },
      { id: 'two', name: 'Example' },
    ],
  }));
}

for (const [field, value] of [
  ['Port', '3307'],
  ['Benutzer', 'other'],
] as const)
  test(`another_${field === 'Port' ? 'port' : 'user'}_needs_the_password_again`, async () => {
    const of = company();
    const prepare = spy(of, 'settings.prepare');
    await open(of);

    await inGroup('Datenbank', field).fill(value);

    await expect.element(password()).toHaveValue('');
    await press('Datenbank', 'Speichern');
    await expect.poll(() => prepare.mock.calls[0]?.[0]).toMatchObject({ password: '' });
  });

test('a_save_without_an_answer_leaves_the_stored_login_unknown', async () => {
  const of = company();
  const view = storedOn(of, 'other.example.org');
  const asked = held<typeof view>();
  spy(of, 'settings.prepare', () => {
    throw new CallProblem('offline');
  });
  await open(of);
  const get = spy(of, 'settings.get', (() => asked.promise) as never);
  await serverField().fill('other.example.org');
  await password().fill('typed-for-other');

  await press('Datenbank', 'Speichern');

  await expect.poll(() => get.mock.calls.length).toBe(1);
  await expect.element(password()).toHaveValue('');
  await serverField().fill('db.example.org');
  await expect.element(password()).toHaveValue('');
  asked.give(view);
  await serverField().fill('other.example.org');
  await expect.element(password()).toHaveValue('gespeichert');
});

test('a_typed_password_keeps_its_server', async () => {
  const of = company();
  const moved = storedOn(of, 'other.example.org');
  await open(of);
  await typePassword('typed-for-first');
  spy(of, 'settings.get', () => moved);

  await settings.load();

  await expect.element(serverField()).toHaveValue('db.example.org');
  await expect.element(password()).toHaveValue('typed-for-first');
});

test('a_new_stored_server_drops_what_was_answered', async () => {
  const of = company();
  const moved = storedOn(of, 'other.example.org');
  withTwoCompanies(of);
  const prepare = spy(of, 'settings.prepare');
  await open(of);
  await press('Datenbank', 'Prüfen');
  await group('Datenbank').getByLabelText('Example').click();
  spy(of, 'settings.get', () => moved);

  await settings.load();

  await expect.element(serverField()).toHaveValue('other.example.org');
  await expect.element(connected()).not.toBeInTheDocument();
  await typePassword('typed');
  await press('Datenbank', 'Speichern');
  await expect.poll(() => prepare.mock.calls[0]?.[0]).toMatchObject({ companyId: null });
});

test('revoking_leaves_the_focus_where_the_ceo_went', async () => {
  const of = company();
  const gone = held<object>();
  spy(of, 'approvals.revoke', (() => gone.promise) as never);
  await open(of);
  await press('Dauerhafte Erlaubnisse', 'dotnet test entziehen');
  await inGroup('Dieses Gerät', 'Name dieses Geräts').click();

  gone.give({});

  await expect.element(group('Dauerhafte Erlaubnisse')).not.toMatchTextContent(/dotnet test/);
  await calm();
  await expect.element(inGroup('Dieses Gerät', 'Name dieses Geräts')).toHaveFocus();
});

test('no_password_is_not_called_stored', async () => {
  await open();
  await serverField().fill('other.example.org');

  await press('Datenbank', 'Speichern');

  await expect.element(applyHint()).toBeVisible();
  await expect.element(password()).toHaveValue('');
});

test('another_password_was_never_checked', async () => {
  await open();
  await press('Datenbank', 'Prüfen');
  await expect.element(connected()).toBeVisible();

  await typePassword('another');

  await expect.element(connected()).not.toBeInTheDocument();
});

test('closing_while_a_new_server_is_saved_keeps_its_password', async () => {
  const of = company();
  const answer = of.calls['settings.prepare']({} as never);
  const late = held<typeof answer>();
  spy(of, 'settings.prepare', (() => late.promise) as never);
  await open(of);
  await serverField().fill('other.example.org');
  await password().fill('typed-for-other');
  await press('Datenbank', 'Speichern');
  layout.closeSheet();
  await expect.element(group('Datenbank')).not.toBeInTheDocument();

  late.give(answer);
  await calm();
  layout.openPanel('settings');

  await expect.element(password()).toHaveValue('gespeichert');
});

test('a_failed_check_of_another_server_says_nothing', async () => {
  const of = company();
  const late = held<object>();
  spy(of, 'settings.connect', (() => late.promise) as never);
  await open(of);
  await press('Datenbank', 'Prüfen');
  await serverField().fill('other.example.org');

  late.fail(new CallProblem('failed'));
  await calm();

  await expect
    .element(page.getByText('Nicht geprüft. Versuch es noch einmal.'))
    .not.toBeInTheDocument();
});

test('a_password_typed_while_saving_stays', async () => {
  const of = company();
  const answer = of.calls['settings.prepare']({} as never);
  const late = held<typeof answer>();
  spy(of, 'settings.prepare', (() => late.promise) as never);
  await open(of);
  await inGroup('Datenbank', 'Datenbankname').fill('other');
  await press('Datenbank', 'Speichern');
  await typePassword('newer');

  late.give(answer);

  await expect.element(applyHint()).toBeVisible();
  await expect.element(password()).toHaveValue('newer');
});

test('the_company_goes_with_port_and_name', async () => {
  const of = company();
  withTwoCompanies(of);
  const prepare = spy(of, 'settings.prepare');
  await open(of);

  for (const [index, [field, value]] of [
    ['Port', '3307'],
    ['Datenbankname', 'other'],
  ].entries()) {
    await press('Datenbank', 'Prüfen');
    await group('Datenbank').getByLabelText('Example').click();
    await inGroup('Datenbank', field!).fill(value!);
    await press('Datenbank', 'Speichern');
    await expect.poll(() => prepare.mock.calls[index]?.[0]).toMatchObject({ companyId: null });
  }
});

test('a_port_above_65535_is_refused', async () => {
  const of = company();
  const prepare = spy(of, 'settings.prepare');
  await open(of);
  await inGroup('Datenbank', 'Port').fill('65536');

  await press('Datenbank', 'Speichern');

  await expect.element(inGroup('Datenbank', 'Port')).toHaveAttribute('aria-invalid', 'true');
  expect(prepare).not.toHaveBeenCalled();
});

test('a_late_load_does_not_bring_the_old_server_back', async () => {
  const of = company();
  const first = of.calls['settings.get']({});
  const fresh = storedOn(of, 'other.example.org');
  const old = held<typeof first>();
  await open(of);
  layout.closeSheet();
  await expect.element(group('Datenbank')).not.toBeInTheDocument();
  const get = spy(of, 'settings.get', (() => old.promise) as never);
  layout.openPanel('settings');
  await expect.poll(() => get.mock.calls.length).toBe(1);
  await serverField().fill('other.example.org');
  await press('Datenbank', 'Speichern');
  await expect.element(applyHint()).toBeVisible();
  get.mockImplementation(() => fresh);

  old.give(first);
  await calm();

  await expect.element(serverField()).toHaveValue('other.example.org');
});

test('an_older_load_does_not_win', async () => {
  const of = company();
  const first = of.calls['settings.get']({});
  const older = held<typeof first>();
  const newer = held<typeof first>();
  const answers = [older, newer];
  const [was, is] = [storedOn(of, 'old.example.org'), storedOn(of, 'new.example.org')];
  await open(of);
  spy(of, 'settings.get', (() => answers.shift()!.promise) as never);
  const loads = [settings.load(), settings.load()];

  newer.give(is);
  older.give(was);
  await Promise.all(loads);

  await expect.element(serverField()).toHaveValue('new.example.org');
});

test('a_refused_motion_switch_moves_back', async () => {
  const of = company();
  spy(of, 'settings.motion', () => {
    throw new CallProblem('failed');
  });
  await open(of);
  const motion = group('Dieses Gerät').getByRole('switch', { name: 'Bewegung' });

  await motion.click();

  await expect.element(page.getByText('Nicht gespeichert. Versuch es noch einmal.')).toBeVisible();
  await expect.element(motion).toBeChecked();
});

test('a_failed_confirmation_stays_unconfirmed', async () => {
  const of = company();
  const view = of.calls['settings.get']({});
  of.calls['settings.get'] = () => ({
    ...view,
    projects: { ...view.projects, blockedWords: null },
  });
  spy(of, 'settings.save', () => {
    throw new CallProblem('database');
  });
  await open(of);

  await press('Projekte', 'Bestätigen');

  await expect.element(page.getByText('Nicht gespeichert. Versuch es noch einmal.')).toBeVisible();
  await expect.element(group('Projekte')).toMatchTextContent(/Sieh die Sperrwörter durch/);
});

test('a_load_keeps_what_was_typed_in_a_group', async () => {
  await open();
  await inGroup(personGroup, 'Name').fill('Bea Beispiel');

  await settings.load();
  await calm();

  await expect.element(inGroup(personGroup, 'Name')).toHaveValue('Bea Beispiel');
});

test('a_failed_save_can_be_tried_again', async () => {
  const of = company();
  spy(of, 'settings.save', () => {
    throw new CallProblem('failed');
  });
  await open(of);
  await inGroup(personGroup, 'Name').fill('Bea');

  await press(personGroup, 'Speichern');

  await expect.element(page.getByText('Nicht gespeichert. Versuch es noch einmal.')).toBeVisible();
  await expect.element(saveButton(personGroup)).toBeEnabled();
});

const waiting = () =>
  company((of) => {
    of.sections.host = of.sections.host.map((view) => ({ ...view, needsApply: true }));
  });

const applyButton = () => page.getByRole('button', { name: 'Jetzt anwenden' });

test('a_waiting_change_shows_after_a_reload', async () => {
  await open(waiting());

  await applyButton().click();

  await expect.element(applyHint()).not.toBeInTheDocument();
});

test('the_account_view_shows_the_same_hint', async () => {
  start(waiting());

  await render(Accounts);

  await expect.element(applyButton()).toBeVisible();
});

test('a_mark_saved_while_applying_keeps_the_hint_of_the_account', async () => {
  const of = company();
  const applied = held<object>();
  spy(of, 'settings.apply', (() => applied.promise) as never);
  start(of);
  await render(Accounts);
  const mark = page.getByLabelText('Warnen ab (Prozent)');
  const saveMark = page.getByRole('button', { name: 'Schwelle speichern' });
  await mark.fill('70');
  await saveMark.click();
  await applyButton().click();
  await mark.fill('60');
  await saveMark.click();
  await calm();

  applied.give({});

  await expect.element(applyButton()).not.toHaveAttribute('aria-busy');
  await calm();
  await expect.element(applyHint()).toBeVisible();
});

test('the_warning_mark_is_set_only_at_the_account', async () => {
  const of = company();
  const save = spy(of, 'settings.save');
  await open(of);
  await expect.element(group('Dieses Gerät')).not.toMatchTextContent(/Warnen ab/);

  await inGroup('Dieses Gerät', 'Name dieses Geräts').fill('Laptop');
  await press('Dieses Gerät', 'Speichern');

  const { warnAt } = of.calls['settings.get']({}).device;
  await expect.poll(() => save.mock.calls[0]?.[0]).toMatchObject({ device: { warnAt } });
});

test('the_keys_have_a_group_of_their_own', async () => {
  await open();

  await expect.element(group('Tasten')).toMatchTextContent(/Esc/);
  await expect.element(group('Dieses Gerät')).not.toMatchTextContent(/Esc/);
});

test('the_rare_lists_are_folded_and_say_what_they_do', async () => {
  await open();
  const unfold = page.getByRole('button', { name: 'Ausnahmen und Sperren' });
  await expect.element(unfold).toHaveAttribute('aria-expanded', 'false');
  await expect.element(group('Projekte')).not.toMatchTextContent(/Sperrwörter/);

  await unfold.click();

  for (const sentence of [
    /auch wenn ihr Besitzer oben fehlt/,
    /bleiben gesperrt, auch bei erlaubtem Besitzer/,
    /in denen eines dieser Wörter vorkommt/,
  ])
    await expect.element(group('Projekte')).toMatchTextContent(sentence);
});

test('the_database_is_saved_only_after_a_change', async () => {
  await open();
  const saveButton = group('Datenbank').getByRole('button', { name: 'Speichern', exact: true });
  await expect.element(saveButton).toBeDisabled();

  await inGroup('Datenbank', 'Datenbankname').fill('other');

  await expect.element(saveButton).toBeEnabled();
});

test('a_failed_group_says_what_did_not_happen', async () => {
  const of = company();
  spy(of, 'settings.save', () => {
    throw new CallProblem('failed');
  });
  await open(of);
  await inGroup('Dieses Gerät', 'Name dieses Geräts').fill('Laptop');
  await press('Dieses Gerät', 'Speichern');

  await expect
    .element(group('Dieses Gerät').getByRole('alert'))
    .toHaveTextContent('Nicht gespeichert. Versuch es noch einmal.');
});
