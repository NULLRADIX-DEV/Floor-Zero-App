import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { live } from '../src/api/live.svelte';
import type { LiveBatch } from '../src/api/types.gen';
import { spoken } from '../src/frame/announce.svelte';
import { layout } from '../src/frame/layout.svelte';
import { setMotion } from '../src/motion/timing';
import { sampleCompany } from '../src/sample/company';
import { brokenSource, sampleSource } from '../src/sample/sampleSource';
import type { LiveSource } from '../src/api/source';
import type { MountStage, Stage } from '../src/stage/stage';
import { forgetLastClick } from './support/clicks';
import { calm } from './support/frames';
import { standIns } from './support/panels';
import StandInDetail from './support/StandInDetail.svelte';
import { ScriptedSource } from './support/scriptedSource';
import { mountPlaceholder } from '../src/stage/placeholder/mount';

const stage = {
  update: vi.fn<Stage['update']>(),
  cover: vi.fn<Stage['cover']>(),
  look: vi.fn<Stage['look']>(),
  where: vi.fn(() => null),
  pause: vi.fn<Stage['pause']>(),
  destroy: vi.fn(),
};
const mountStage: MountStage = () => stage;

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  forgetLastClick();
});

afterEach(() => {
  layout.close();
  layout.close();
  layout.wide = false;
  forgetState();
  vi.useRealTimers();
  vi.clearAllMocks();
  sessionStorage.clear();
});

// the host switches motion on, a test wants to see where things end up
function stillSource() {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({ ...view, motion: false }));
  return sampleSource({ ...company, sections: { ...company.sections, host } });
}

// the store is shared, the next test starts without it
function forgetState(): void {
  const source = new ScriptedSource();
  live.start(source);
  source.last.batch({ epoch: 'none', seq: 1, fresh: true, changes: [] });
  live.stop();
}

async function open(source: LiveSource = stillSource(), mount: MountStage | null = mountStage) {
  live.start(source);
  const view = await render(App, { panels: standIns, mount: mount ?? mountPlaceholder });
  await calm();
  return view;
}

const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const nameOf = (element: Element) =>
  element.getAttribute('aria-label') ??
  element.getAttribute('placeholder') ??
  // a button that swaps its words keeps the other one hidden
  (element as HTMLElement).innerText.trim();
const strip = () => document.querySelector('.strip')?.textContent?.trim() ?? '';
const nav = (name: RegExp) => page.getByRole('navigation').getByRole('button', { name });
const sheetTitle = () => page.getByRole('heading', { level: 2 });
const rect = (selector: string) => document.querySelector(selector)!.getBoundingClientRect();

test('office_fills_the_window_behind_the_menus', async () => {
  await open(stillSource(), null);
  const office = document.querySelector('.stage')!;

  expect(office.getBoundingClientRect()).toMatchObject({ x: 0, y: 0, width: 1440, height: 900 });
  expect(office.contains(document.elementFromPoint(720, 450))).toBe(true);
  await nav(/Protokoll/).click();
  expect(office.contains(document.elementFromPoint(100, 130))).toBe(false);
  expect(office.getBoundingClientRect()).toMatchObject({ width: 1440, height: 900 });
});

test.for([390, 1180, 1440])('the_sample_company_says_so_beside_the_name at %i', async (width) => {
  await page.viewport(width, 900);
  await open();
  const label = page.getByText('Beispielfirma', { exact: true });

  await expect.element(label).toBeVisible();
  const edges = [...document.querySelectorAll('header > :not([hidden])')].map((part) =>
    part.getBoundingClientRect(),
  );
  expect(edges.at(-1)!.right).toBeLessThanOrEqual(width);
  for (const [index, edge] of edges.slice(1).entries())
    expect(edge.left).toBeGreaterThanOrEqual(edges[index]!.right);

  live.start(new ScriptedSource());
  await expect.element(label).not.toBeInTheDocument();
});

test('stage_learns_what_is_covered', async () => {
  await open();
  const cover = () => stage.cover.mock.lastCall![0];

  expect(cover()).toEqual({ top: 64, right: 0, bottom: 100, left: 0 });
  await nav(/To-dos/).click();
  await expect.poll(cover).toMatchObject({ left: 364 });
  await nav(/Chats/).click();
  await expect.poll(cover).toMatchObject({ right: 372 });
  await button('Größer').click();
  await expect.poll(cover).toMatchObject({ right: 760 });
  await page.viewport(700, 900);
  await expect.poll(cover).toMatchObject({ left: 364, right: 336 });
  expect(stage.update.mock.lastCall![0]).toHaveLength(8);
});

test('opening_a_second_sheet_replaces_the_first', async () => {
  await open();
  await nav(/To-dos/).click();
  const sheet = document.querySelector('section')!;
  await nav(/Protokoll/).click();

  await expect.element(sheetTitle()).toHaveTextContent('Protokoll');
  expect([...document.querySelectorAll('section')]).toEqual([sheet]);
  await expect.poll(() => sheet.getBoundingClientRect().width).toBe(640);
  expect(sheet.getBoundingClientRect()).toMatchObject({ x: 24, y: 100 });
});

test('sheet_and_chat_are_open_together', async () => {
  await open();
  await nav(/To-dos/).click();
  await nav(/Chats/).click();

  await expect.element(sheetTitle()).toBeVisible();
  expect(rect('aside')).toMatchObject({ right: 1440, y: 0, width: 372, height: 900 });
  await expect.element(page.getByPlaceholder('Sag Helena, was ansteht')).not.toBeVisible();
  expect(rect('header nav').right).toBeLessThan(1440 - 372);
});

test('the_views_fold_when_the_chat_takes_their_room', async () => {
  await page.viewport(1180, 800);
  await open();
  await nav(/Chats/).click();

  await expect.element(button('Menü')).toBeVisible();
  await expect.element(page.getByRole('navigation')).not.toBeInTheDocument();
  expect(rect('header .end').right).toBeLessThanOrEqual(1180 - 372);
  await userEvent.keyboard('{Escape}');
  await expect.element(nav(/Chats/)).toHaveFocus();
});

test('name_on_the_plan_opens_the_talk', async () => {
  await open(stillSource(), null);
  await page.getByRole('button', { name: /Kai Nowak/ }).click();

  await expect.element(page.getByTestId('talk')).toBeVisible();
  expect(page.getByTestId('talk').element().textContent).toMatch(/0003$/);
});

test('escape_closes_the_topmost', async () => {
  await open();
  await userEvent.keyboard('2');
  await userEvent.keyboard('1');
  await expect.element(page.getByTestId('talk')).toBeVisible();

  await userEvent.keyboard('{Escape}');
  await expect.element(page.getByTestId('talk')).not.toBeInTheDocument();
  await expect.element(sheetTitle()).toBeVisible();
  await userEvent.keyboard('{Escape}');
  await expect.element(sheetTitle()).not.toBeInTheDocument();
});

test('keys_do_nothing_while_typing', async () => {
  await open();
  await userEvent.keyboard('/');
  const line = page.getByPlaceholder('Sag Helena, was ansteht');
  await expect.element(line).toHaveFocus();

  await userEvent.keyboard('2/');

  await expect.element(line).toHaveValue('2/');
  await expect.element(sheetTitle()).not.toBeInTheDocument();
});

test('escape_leaves_an_empty_field', async () => {
  await open();
  await userEvent.keyboard('/');
  const line = page.getByPlaceholder('Sag Helena, was ansteht');
  await userEvent.keyboard('a{Escape}');
  await expect.element(line).toHaveFocus();

  await userEvent.keyboard('{Backspace}{Escape}');

  await expect.element(line).not.toHaveFocus();
});

test('slash_goes_into_the_open_talk', async () => {
  await open();
  await nav(/Chats/).click();
  await userEvent.keyboard('/');

  await expect.element(page.getByRole('textbox', { name: 'Nachricht' })).toHaveFocus();
});

test('focus_goes_back_after_closing', async () => {
  await open();
  const opener = nav(/To-dos/);
  await opener.click();
  await expect.element(sheetTitle()).toHaveFocus();
  await nav(/Protokoll/).click();
  forgetLastClick();
  await button('Schließen').click();
  await expect.element(opener).toHaveFocus();

  const chats = nav(/Chats/);
  await chats.click();
  await userEvent.keyboard('{Escape}');
  await expect.element(chats).toHaveFocus();
});

test('numbers_and_dots_come_from_the_views', async () => {
  await open();

  expect(nav(/To-dos/).element().textContent).toContain('2');
  expect(nav(/Konto/).element().querySelector('.dot')).not.toBeNull();
  await expect.element(page.getByText('arbeiten')).toBeVisible();
  expect(document.querySelector('.numbers')!.textContent!.replace(/\s+/g, ' ').trim()).toBe(
    '6 arbeiten1 wartet1 frei',
  );
});

test('a_quiet_view_opens_without_a_button_in_the_head', async () => {
  const quiet = { ...standIns[1]!, id: 'room', title: 'Raum', quiet: true };
  live.start(stillSource());
  await render(App, { panels: [...standIns, quiet], mount: mountStage });
  await calm();

  expect(nav(/Raum/).elements()).toHaveLength(0);
  layout.openPanel('room');
  await expect.element(page.getByRole('heading', { name: 'Raum' })).toBeVisible();
});

test('nothing_read_shows_no_numbers', async () => {
  await open(new ScriptedSource());

  await expect.poll(() => document.querySelector('.numbers')).toBeNull();
});

test('a_message_that_is_not_sent_stays', async () => {
  const source = stillSource();
  const call = vi.fn(() => Promise.reject(new Error('gone')));
  await open({ ...source, call });
  const line = page.getByPlaceholder('Sag Helena, was ansteht');
  await line.fill('Summe ausgeben');
  await button('Senden').click();

  await expect.element(page.getByText('Nicht gesendet. Versuch es noch einmal.')).toBeVisible();
  await expect.element(line).toHaveValue('Summe ausgeben');
});

test('a_sent_message_opens_the_talk', async () => {
  await open();
  const line = page.getByPlaceholder('Sag Helena, was ansteht');
  await line.fill('Summe ausgeben');
  await userEvent.keyboard('{Enter}');

  await expect.element(page.getByTestId('talk')).toBeVisible();
  expect(document.querySelector<HTMLInputElement>('footer input')!.value).toBe('');
});

const host = (phase: string, message = '', seq = 1, fresh = true): LiveBatch => ({
  epoch: 'e',
  seq,
  fresh,
  changes: [
    {
      name: 'host',
      removed: [],
      items: [{ id: 'host', phase, message, since: new Date(2026, 0, 15, 14, 24), motion: false }],
    },
  ],
});

test('each_trouble_shows_its_strip', async () => {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  const source = new ScriptedSource();
  await open(source);
  const says = (text: string) => expect.poll(strip).toBe(text);

  source.last.batch(host('ready'));
  await says('');

  source.last.end('lost');
  await says('');
  await vi.advanceTimersByTimeAsync(2000);
  const broken = 'Verbindung unterbrochen. Floor Zero versucht es weiter.';
  await says(broken);
  expect(spoken.text).toBe(broken);
  await vi.advanceTimersByTimeAsync(30_000);
  await says('Floor Zero antwortet nicht. Wurde es neu gestartet, öffne ein neues Fenster.');

  source.last.batch(host('ready'));
  await says('');
  await expect.poll(() => spoken.text).toBe('Verbindung wieder da.');

  source.last.batch(host('noDatabase', '', 2, false));
  await says(
    'Die Datenbank antwortet nicht. Laufende Arbeit geht weiter, Neues startet erst mit Verbindung.',
  );

  source.last.batch(host('needsUpdate', '', 3, false));
  await says('Die Datenbank passt noch nicht zu dieser Version. Jetzt anpassen');

  const message = 'Das Datenbankschema ist neuer als dieses Floor Zero. Bitte aktualisieren.';
  source.last.batch(host('blocked', message, 4, false));
  await says(message);

  sessionStorage.setItem('floorzero.secret', 'old');
  source.last.end('closed');
  await says(
    'Floor Zero wurde neu gestartet. Die Arbeit läuft weiter, dieses Fenster gehört zum alten Start. Nimm das neue Fenster.',
  );
});

test('a_kept_state_names_its_time', async () => {
  await open(brokenSource());

  await expect.poll(strip).toContain('Du siehst den Stand von');
});

test('narrow_window_keeps_everything_reachable', async () => {
  await page.viewport(1100, 800);
  await open();
  await expect.element(page.getByRole('navigation')).not.toBeInTheDocument();
  for (const view of standIns) {
    forgetLastClick();
    await button('Menü').click();
    await page.getByRole('menuitem', { name: new RegExp(`^${view.title}`) }).click();
    const shown =
      view.width === 'dock' ? page.getByTestId('talk') : page.getByRole('heading', { level: 2 });
    await expect.element(shown).toBeVisible();
  }

  await page.viewport(390, 844);
  await calm();
  for (const sheet of ['section', 'aside']) expect(rect(sheet)).toMatchObject({ x: 0, width: 390 });
  // the foot of the page must not show through
  const behind = getComputedStyle(document.querySelector('section')!).backgroundColor;
  expect(behind).toBe('rgb(12, 12, 13)');
  await button('Schließen').first().click();
  layout.close();
  layout.close();
  await calm();
  const shown = [...document.querySelectorAll('header button, footer input, footer button')].filter(
    (element) => element.checkVisibility() && !element.closest('[popover]'),
  );
  expect(shown.map(nameOf)).toEqual(['Menü', 'Anhalten', 'Sag Helena, was ansteht', 'Senden']);
  for (const box of [...shown, document.querySelector('header .end span:last-child')!].map(
    (element) => element.getBoundingClientRect(),
  )) {
    expect(box.left).toBeGreaterThanOrEqual(0);
    expect(box.right).toBeLessThanOrEqual(390);
    expect(box.bottom).toBeLessThanOrEqual(844);
  }
});

test.for([
  ['To-dos', 'narrow'],
  ['Chats', 'dock'],
] as const)('a_detail_has_a_name_and_a_way_back %s', async ([title, width]) => {
  const view = { id: 'x', title, order: 0, width, component: StandInDetail };
  live.start(stillSource());
  await render(App, { panels: [view], mount: mountStage });
  await nav(new RegExp(title)).click();
  const row = button('Anleitung öffnen');
  const head = page.getByRole('heading', { level: 2, name: 'Anleitung' });

  await row.click();
  await expect.element(head).toHaveFocus();
  forgetLastClick();
  await page
    .elementLocator(document.querySelector('[data-part]')!)
    .getByRole('button', { name: title })
    .click();
  await expect.element(head).not.toBeInTheDocument();
  await expect.element(row).toHaveFocus();

  await userEvent.keyboard('{Enter}');
  await expect.element(head).toBeVisible();
  await userEvent.keyboard('{Escape}');
  await expect.element(row).toHaveFocus();
  await userEvent.keyboard('{Escape}');
  await expect.element(row).not.toBeInTheDocument();
});

test('a_message_sent_again_keeps_its_id', async () => {
  const source = stillSource();
  const call = vi.fn<LiveSource['call']>(() => Promise.reject(new Error('gone')));
  await open({ ...source, call });
  const line = page.getByPlaceholder('Sag Helena, was ansteht');
  const send = async (times: number) => {
    await userEvent.keyboard('{Enter}');
    await expect.poll(() => call.mock.calls.length).toBe(times);
  };
  const ids = () => call.mock.calls.map(([, request]) => (request as { id: string }).id);

  await line.fill('Summe ausgeben');
  await send(1);
  await send(2);
  await line.fill('Summe doch nicht');
  call.mockResolvedValueOnce({ chatId: 'born' } as never);
  await send(3);
  await expect.element(page.getByTestId('talk')).toBeVisible();
  layout.closeChat();
  await line.fill('Summe doch nicht');
  await line.click();
  await send(4);

  const [first, second, changed, afterSent] = ids();
  expect(second).toBe(first);
  expect(changed).not.toBe(first);
  expect(afterSent).not.toBe(changed);
});

test('a_window_that_was_never_in_is_not_told_of_a_restart', async () => {
  const source = new ScriptedSource();
  await open(source);
  source.last.end('closed');

  await expect
    .poll(strip)
    .toBe('Dieses Fenster hat keinen Zugang. Öffne Floor Zero in einem neuen Fenster.');
});

// nothing lies over the middle of it
function isFree(selector: string): boolean {
  const element = document.querySelector(selector)!;
  const { x, y, width, height } = element.getBoundingClientRect();
  return element.contains(document.elementFromPoint(x + width / 2, y + height / 2));
}

const free = (...selectors: string[]) => expect.poll(() => selectors.filter((s) => !isFree(s)));
const sheetHead = ['section h2', 'section [aria-label="Schließen"]'];
const chatHead = ['aside [aria-label="Schließen"]'];

test.for([390, 820, 900, 1180, 1440])(
  'what_was_opened_last_is_fully_usable at %i',
  async (width) => {
    await page.viewport(width, 900);
    await open();
    live.problem = 'Ein Teil der Anzeige ist stehen geblieben. Lade das Fenster neu. '.repeat(3);
    const beside = width >= 820;

    layout.openPanel('log');
    layout.openChat();
    layout.wide = true;
    await calm();
    await free(...chatHead).toEqual([]);
    if (beside) {
      await free(...sheetHead).toEqual([]);
      expect(rect('section').right).toBeLessThanOrEqual(rect('aside').left);
      expect(rect('header .end').right).toBeLessThanOrEqual(rect('aside').left);
      await free('header .end button', 'header [aria-haspopup="menu"]:not(.end *)').toEqual([]);
    }
    expect(button('Größer').query() !== null || button('Kleiner').query() !== null).toBe(
      width >= 900,
    );

    layout.openPanel('log');
    await calm();
    await free(...sheetHead).toEqual([]);
    if (beside) await free(...chatHead).toEqual([]);

    forgetLastClick();
    await button('Hinweis schließen').click();
    await expect.poll(strip).toBe('');
  },
);

const focusIn = (selector: string) =>
  expect.poll(() => document.activeElement?.closest(selector)?.tagName ?? 'nowhere');

test.for(['Enter', 'Senden'])(
  'after_sending_with_%s_the_focus_is_in_the_writing_field',
  async (how) => {
    await open();
    await userEvent.keyboard('/');
    await userEvent.keyboard('Summe');
    forgetLastClick();
    await (how === 'Enter' ? userEvent.keyboard('{Enter}') : button('Senden').click());

    await expect.element(page.getByTestId('talk')).toBeVisible();
    await calm();
    await expect.element(page.getByRole('textbox', { name: 'Nachricht' })).toHaveFocus();
  },
);

test('opening_the_open_chat_again_brings_the_focus', async () => {
  await page.viewport(390, 844);
  await open();
  await userEvent.keyboard('1');
  await focusIn('aside').toBe('ASIDE');
  await userEvent.keyboard('2');
  await focusIn('section').toBe('SECTION');
  await userEvent.keyboard('1');

  await focusIn('aside').toBe('ASIDE');
});

const hostAs = (changes: object) => {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({ ...view, ...changes }));
  return sampleSource({ ...company, sections: { ...company.sections, host } });
};

test('a_view_that_failed_shows_its_strip', async () => {
  await open();
  live.problem = 'Etwas steht.';

  await expect.poll(strip).toBe('Etwas steht.');
});

test('the_setup_opens_by_itself', async () => {
  await open(hostAs({ phase: 'needsSetup', motion: false }));

  await expect.element(sheetTitle()).toHaveTextContent('Einstellungen');
});

test('the_motion_switch_of_the_host_counts', async () => {
  setMotion(true);
  await open(hostAs({ motion: false }));

  await expect.poll(() => document.documentElement.dataset.motion).toBe('off');
});

test('all_news_of_one_step_are_said_together', async () => {
  const source = new ScriptedSource();
  await open(source);
  source.last.batch(host('ready'));
  await calm();
  const question = { id: 'q', personId: null, state: 'open' };
  const orders = ['Eins', 'Zwei'].map((title) => ({ id: title, title, state: 'done' }));
  source.last.batch({
    epoch: 'e',
    seq: 2,
    fresh: false,
    changes: [
      { name: 'questions', items: [question], removed: [] },
      { name: 'orders', items: orders, removed: [] },
    ],
  });

  await expect.poll(() => spoken.text).toBe('Neue Frage. Fertig: Eins Fertig: Zwei');
});

test('the_focus_falls_back_to_the_menu', async () => {
  await open();
  await nav(/To-dos/).click();
  await page.viewport(1000, 800);
  await expect.element(button('Menü')).toBeVisible();
  await userEvent.keyboard('{Escape}');

  await expect.element(button('Menü')).toHaveFocus();
});

test('a_folded_bar_still_shows_that_something_waits', async () => {
  await page.viewport(1000, 800);
  await open();

  await expect.poll(() => document.querySelector('header [aria-haspopup] .dot')).not.toBeNull();
});

test('an_old_state_names_day_and_time', async () => {
  const source = new ScriptedSource();
  await open(source);
  source.last.batch(host('ready'));
  source.last.batch(host('noDatabase', '', 2, false));
  const person = sampleCompany().sections.people[0]!;
  source.last.batch({
    epoch: 'e',
    seq: 3,
    fresh: false,
    changes: [{ name: 'people', items: [person], removed: [] }],
  });

  await expect.poll(strip).toContain('den Stand von 15.01. 14:24. Laufende');
});

// the real views, not the stand-ins
async function openApp(source: LiveSource = stillSource()) {
  live.start(source);
  await render(App, { mount: mountStage });
  await calm();
}

const inTalkField = () =>
  expect.poll(() => document.activeElement?.matches('[data-part="chat"] [data-write] textarea'));

test.for([390, 1440])('the_real_chat_opens_in_its_writing_field at %i', async (width) => {
  await page.viewport(width, 844);
  await openApp();
  await userEvent.keyboard('/');
  await userEvent.keyboard('Summe');
  await userEvent.keyboard('{Enter}');

  await expect.poll(() => document.querySelector('[data-part="chat"]')).not.toBeNull();
  await calm();
  await inTalkField().toBe(true);
});

test('slash_opens_the_chat_when_the_line_is_covered', async () => {
  await page.viewport(390, 844);
  await open();
  await userEvent.keyboard('2');
  await focusIn('section').toBe('SECTION');
  await userEvent.keyboard('/');

  await expect.element(page.getByRole('textbox', { name: 'Nachricht' })).toHaveFocus();
});

test('slash_brings_the_covered_chat_to_the_front', async () => {
  await page.viewport(390, 844);
  await open();
  await userEvent.keyboard('1');
  await userEvent.keyboard('2');
  await focusIn('section').toBe('SECTION');
  await userEvent.keyboard('/');

  await expect.element(page.getByRole('textbox', { name: 'Nachricht' })).toHaveFocus();
  expect(isFree('aside textarea')).toBe(true);
});

const ring = () => getComputedStyle(document.querySelector('[data-part="chat"] h2')!).outlineStyle;
const headHasFocus = () => expect.poll(() => document.activeElement?.tagName).toBe('H2');

test('the_name_of_the_talk_has_a_ring_only_after_a_key', async () => {
  await openApp();
  // coming from a field, the browser would ring the heading by itself
  await page.getByPlaceholder('Sag Helena, was ansteht').click();
  await nav(/Chats/).click();
  await headHasFocus();
  expect(ring()).toBe('none');
  await userEvent.keyboard('{Shift}');
  expect(ring()).toBe('none');

  await userEvent.keyboard('{Escape}');
  layout.closeChat();
  await calm();
  forgetLastClick();
  await userEvent.keyboard('1');
  await headHasFocus();
  expect(ring()).toBe('solid');
});

test('the_covered_page_is_out_of_reach', async () => {
  await page.viewport(390, 844);
  await open();
  const inert = () =>
    ['footer', '.stage'].map((s) => document.querySelector(s)!.matches('[inert]'));
  expect(inert()).toEqual([false, false]);
  await userEvent.keyboard('2');
  await expect.poll(inert).toEqual([true, true]);
  await userEvent.keyboard('{Escape}');
  await expect.poll(inert).toEqual([false, false]);
  await page.viewport(1440, 900);
  await userEvent.keyboard('2');
  await expect.element(sheetTitle()).toBeVisible();
  expect(inert()).toEqual([false, false]);
});

const moves = (selector: string) =>
  document
    .querySelector(selector)!
    .getAnimations()
    .flatMap((animation) => (animation.effect as KeyframeEffect).getKeyframes())
    .filter((frame) => 'transform' in frame).length;

test('the_dock_and_the_strip_ride_to_their_new_place', async () => {
  setMotion(true);
  await open(sampleSource());
  live.problem = 'Etwas steht.';
  await expect.poll(strip).toBe('Etwas steht.');

  layout.openChat();
  await expect.poll(() => moves('.place')).toBeGreaterThan(0);
  await expect.poll(() => moves('.place')).toBe(0);
  forgetLastClick();
  await button('Größer').click();
  await expect.poll(() => moves('aside')).toBeGreaterThan(0);
});

test('the_menu_marks_the_open_view', async () => {
  await page.viewport(1000, 800);
  await open();
  await userEvent.keyboard('3');
  await button('Menü').click();

  const marked = () =>
    [...document.querySelectorAll('header [role="menuitem"]')]
      .filter((entry) => entry.textContent!.includes('offen'))
      .map((entry) => entry.querySelector('span')!.textContent);
  await expect.poll(marked).toEqual(['Protokoll']);
});

test('a_window_in_the_background_rests_from_the_start', async () => {
  vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
  await open();

  expect(stage.pause.mock.lastCall).toEqual([true]);
  vi.restoreAllMocks();
});

test('the_head_comes_before_the_people', async () => {
  await open(stillSource(), null);
  const head = document.querySelector('header')!;
  const person = page.getByRole('button', { name: /Kai Nowak/ }).element();

  expect(head.compareDocumentPosition(person) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
});

const long = 'Ein Teil der Anzeige ist stehen geblieben. Lade das Fenster neu. ';
const troubles: [string, object, () => void][] = [
  ['closed', {}, () => (live.status = 'closed')],
  ['gone', {}, () => (live.goneFor = true)],
  ['lost', {}, () => (live.lostFor = true)],
  ['blocked', { phase: 'blocked', message: long.repeat(2) }, () => {}],
  ['noDatabase', { phase: 'noDatabase' }, () => {}],
  ['needsUpdate', { phase: 'needsUpdate' }, () => {}],
  ['problem', {}, () => (live.problem = long.repeat(2))],
];

function troubled(changes: object): LiveSource {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({ ...view, motion: false, ...changes }));
  const alarm = company.sections.alarm.map((view) => ({
    ...view,
    open: true,
    since: company.sections.host[0]!.since,
    unsaved: ['acme/shop', 'acme/docs'],
  }));
  return sampleSource({ ...company, sections: { ...company.sections, host, alarm } });
}

// title, close button and the first controls with a strip on top of them
function covered(part: string): string[] {
  const controls = [...document.querySelectorAll(`${part} :is(button, input, textarea)`)]
    .filter((control) => control.checkVisibility())
    .slice(0, 6);
  const titles = [...document.querySelectorAll(`${part} h2`)];
  const close = document.querySelector(`${part} [aria-label="Schließen"]`)!;
  return [close, ...titles, ...controls]
    .filter((element) => {
      const { left, right, top, bottom } = element.getBoundingClientRect();
      return [left + 4, (left + right) / 2, right - 4].some((x) =>
        [top + 2, (top + bottom) / 2, bottom - 2].some((y) =>
          document.elementFromPoint(x, y)?.closest('.place'),
        ),
      );
    })
    .map(nameOf);
}

test.for(troubles)('no_strip_covers_a_view %s', async ([, changes, trouble]) => {
  await page.viewport(390, 844);
  await openApp(troubled(changes));
  trouble();
  await expect.poll(() => document.querySelectorAll('.place > *').length).toBe(2);
  await calm();

  for (const panel of layout.panels) {
    layout.openPanel(panel.id);
    await calm();
    // the setup is a dialog of its own, above everything
    const own = panel.width === 'dock' ? '[data-part="chat"]' : '[data-part="sheet"]';
    const part = document.querySelector('dialog[open]') ? 'dialog' : own;
    await expect.poll(() => [panel.id, covered(part)]).toEqual([panel.id, []]);
    await free(`${part} [aria-label="Schließen"]`).toEqual([]);
    const close = rect(`${part} [aria-label="Schließen"]`);
    expect(close.bottom).toBeLessThanOrEqual(844);
    layout.closeChat();
    layout.closeSheet();
    await calm();
  }
});

test('a_low_sheet_leaves_the_upper_part_to_the_office', async () => {
  await page.viewport(390, 844);
  const low = { ...standIns[1]!, id: 'figure', title: 'Figur', low: true };
  live.start(stillSource());
  await render(App, { panels: [...standIns, low], mount: mountStage });
  await calm();
  layout.openPanel('figure');
  await calm();

  const sheet = rect('[data-part="sheet"]');
  expect(Math.round(sheet.top)).toBe(844 - 464);
  expect(Math.round(sheet.bottom)).toBe(844);
  expect(document.querySelector<HTMLElement>('.stage')!.inert).toBe(false);
  expect(document.querySelector('footer')!.inert).toBe(true);
  expect(stage.cover).toHaveBeenLastCalledWith({ top: 64, right: 0, bottom: 464, left: 0 });
});
