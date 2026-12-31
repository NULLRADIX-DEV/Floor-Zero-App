import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { live } from '../src/api/live.svelte';
import { layout } from '../src/frame/layout.svelte';
import { panels } from '../src/frame/panels';
import '../src/look/base.css';
import { setMotion } from '../src/motion/timing';
import type { Place } from '../src/office/office';
import { officeControls } from '../src/office/ui/officeState.svelte';
import { radio } from '../src/radio/radio.svelte';
import { sampleCompany } from '../src/sample/company';
import { stageStatus } from '../src/stage/stageStatus.svelte';
import { forgetLastClick, setGuard } from './support/clicks';
import { fakeOffice } from './support/fakeOffice';
import { calm } from './support/frames';
import { pushingSample } from './support/pushing';
import { silence } from './support/silence';

const station = vi.hoisted(() => ({
  id: 'own',
  name: 'Stille',
  address: '',
  page: 'https://example.org/radio',
  words: 'ruhig leer',
}));
vi.mock('../src/radio/favourite', () => ({ stationOf: () => station }));

const sound = silence();
let fake: ReturnType<typeof fakeOffice>;

beforeEach(async () => {
  // a browser lets nothing sound before somebody clicked
  await userEvent.click(document.body);
  setMotion(false);
  setGuard(0);
  forgetLastClick();
  station.address = sound;
  fake = fakeOffice();
});

afterEach(() => {
  radio.stop();
  layout.closeSheet();
  layout.closeChat();
  officeControls.moved({ level: 'overview' });
  officeControls.meet(null);
  live.stop();
  setGuard(undefined);
});

const idOf = (role: string) =>
  [...live.section('people').values()].find((person) => person.role === role)!.id;
const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });

async function app(width: number, height = 900, company = sampleCompany()) {
  await page.viewport(width, height);
  const host = company.sections.host.map((view) => ({ ...view, motion: false }));
  const running = pushingSample({ ...company, sections: { ...company.sections, host } });
  live.start(running.source);
  await render(App, { panels, office: fake.load });
  await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());
  fake.tell().ready();
  await vi.waitFor(() => expect(stageStatus.phase).toBe('ready'));
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  await calm();
  return running;
}

async function settle(): Promise<void> {
  await calm();
  await calm();
  await calm();
}

// the sound runs at once, however long the browser would take to decode it
async function listen(person = idOf('allrounder')): Promise<void> {
  const sound = vi.spyOn(HTMLMediaElement.prototype, 'play').mockImplementation(async function (
    this: HTMLMediaElement,
  ) {
    this.dispatchEvent(new Event('playing'));
  });
  radio.play(person);
  sound.mockRestore();
  expect(radio.state).toBe('playing');
}

const bar = () => document.querySelector<HTMLElement>('[data-acts]')!;
const seen = (element: Element) => element.checkVisibility({ visibilityProperty: true });
const hit = (element: Element) => {
  const { left, top, width, height } = element.getBoundingClientRect();
  return element.contains(document.elementFromPoint(left + width / 2, top + height / 2));
};
const shownButtons = () => [...bar().querySelectorAll('button')].filter(seen);
const rowButtons = () => shownButtons().filter((one) => !one.closest('.radio, [popover]'));
const offs = () =>
  [...document.querySelectorAll('button')].filter(
    (one) => one.textContent!.trim() === 'Aus' && seen(one),
  );
const overlap = (one: Element, other: Element) => {
  const a = one.getBoundingClientRect();
  const b = other.getBoundingClientRect();
  return a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
};

const widths = [1440, 1300, 1180, 1000, 820, 600, 390];
const opened = [
  [null, false],
  [null, true],
  ['log', false],
  ['log', true],
  ['settings', false],
  ['settings', true],
] as const;

test.for(widths)('off_and_bar_are_never_covered %s', async (width) => {
  await app(width);
  officeControls.moved({ level: 'person', person: idOf('frontend') });
  await listen();

  for (const [sheet, chat] of opened) {
    layout.close();
    layout.close();
    if (sheet) layout.openPanel(sheet);
    if (chat) layout.openChat(null);
    await settle();
    const where = `${width} ${sheet} ${chat}`;

    expect(offs().some(hit), `off at ${where}`).toBe(true);
    const line = document.querySelector('footer form');
    if (line && seen(line) && seen(bar()))
      expect(overlap(bar(), line), `chat line at ${where}`).toBe(false);
    for (const one of rowButtons())
      expect(hit(one), `${one.textContent!.trim()} at ${where}`).toBe(true);
    const tops = rowButtons().map((one) => Math.round(one.getBoundingClientRect().top));
    expect(new Set(tops).size, `rows at ${where}`).toBeLessThan(2);
  }
});

test.for([390, 820])('person_and_radio_stand_in_one_row %s', async (width) => {
  await app(width, 1000);
  if (width === 820) layout.openChat(null);
  officeControls.moved({ level: 'person', person: idOf('frontend') });
  await listen();
  await settle();

  const tops = rowButtons().map((one) => Math.round(one.getBoundingClientRect().top));
  expect(new Set(tops).size).toBe(1);
  await expect.element(button('Mithören')).toBeVisible();
});

test('what_does_not_fit_waits_in_the_menu', async () => {
  await app(390, 844);
  officeControls.moved({ level: 'person', person: idOf('frontend') });
  await settle();

  await button('Mehr').click();
  await page.getByRole('menuitem', { name: 'Tanzen' }).click();

  expect(fake.office.act).toHaveBeenLastCalledWith('dance');
});

test('a_wide_window_needs_no_menu', async () => {
  await app(1440);
  await settle();

  await expect.element(button('Tanzen')).toBeVisible();
  await expect.element(button('Mehr')).not.toBeInTheDocument();
});

const walking = async () => {
  officeControls.moved({ level: 'walk' });
  officeControls.meet(idOf('allrounder'));
  await settle();
};

test.for([1300, 1180, 820, 390])('greeting_stands_above_the_radio %s', async (width) => {
  await app(width);
  await listen();
  if (width >= 1180) layout.openChat(null);
  await walking();
  const greeting = () => button(/Mit Kai reden/).element();

  expect(overlap(greeting(), bar())).toBe(false);
  expect(hit(greeting())).toBe(true);
});

test('greeting_stands_above_the_trouble_line', async () => {
  station.address = 'data:audio/wav;base64,AAAA';
  await app(1180);
  radio.play(idOf('allrounder'));
  await expect.element(page.getByText('antwortet nicht')).toBeVisible();
  await walking();

  expect(overlap(button(/Mit Kai reden/).element(), bar())).toBe(false);
});

test('a_long_name_leaves_a_margin_to_the_greeting', async () => {
  const company = sampleCompany();
  const long = company.sections.people.find(({ role }) => role === 'allrounder')!;
  Object.assign(long, { name: 'Maximiliane-Theodora-Wilhelmine-Friederike Weißenburg' });
  await app(390, 844, company);
  await walking();

  const { left, right } = button(/reden/).element().getBoundingClientRect();
  expect(left).toBeGreaterThanOrEqual(16);
  expect(right).toBeLessThanOrEqual(374);
});

test('without_the_picture_the_radio_lines_stay_readable', async () => {
  await app(1440);
  await listen();
  fake.tell().failed();
  await settle();

  const lines = document.querySelector('.radio')!;
  expect(lines.getBoundingClientRect().width).toBeGreaterThanOrEqual(240);
  expect(lines.getBoundingClientRect().height).toBeLessThan(160);
});

test.for(['Aus', 'Noch einmal'])('focus_stays_in_the_office_after %s', async (name) => {
  if (name === 'Noch einmal') station.address = 'data:audio/wav;base64,AAAA';
  await app(1440);
  // the retry is offered only beside its person
  if (name === 'Noch einmal') officeControls.moved({ level: 'person', person: idOf('allrounder') });
  radio.play(idOf('allrounder'));
  await expect.element(button(name)).toBeVisible();
  station.address = sound;

  (button(name).element() as HTMLElement).focus();
  await userEvent.keyboard('{Enter}');
  await settle();

  expect(document.activeElement).not.toBe(document.body);
});

test('the_strip_hands_the_focus_on', async () => {
  await app(390, 844);
  await listen();
  layout.openPanel('log');
  await settle();

  (button('Aus').element() as HTMLElement).focus();
  await userEvent.keyboard('{Enter}');
  await settle();

  expect(radio.state).toBe('silent');
  expect(document.activeElement).not.toBe(document.body);
});

test('a_talk_from_the_greeting_gives_the_focus_back', async () => {
  await app(390, 844);
  await walking();
  (button(/Mit Kai reden/).element() as HTMLElement).focus();
  await userEvent.keyboard('{Enter}');
  await settle();

  layout.closeChat();
  await settle();

  expect(document.activeElement).not.toBe(document.body);
});

test('trail_names_the_team_of_an_unknown_role', async () => {
  const company = sampleCompany();
  const writer = company.sections.people.find(({ role }) => role === 'allrounder')!;
  Object.assign(writer, { role: 'writer', team: 'Qualität' });
  await app(1440, 900, company);

  officeControls.moved({ level: 'person', person: writer.id });

  await expect.element(button('Qualität')).toBeVisible();
});

test('numbers_stand_off_the_picture', async () => {
  await app(1440);

  const numbers = document.querySelector('dl.numbers')!;
  expect(getComputedStyle(numbers).textShadow).not.toBe('none');
  const shade = getComputedStyle(document.querySelector('.shade')!).backgroundImage;
  expect(shade.match(/linear-gradient/g)).toHaveLength(2);
});

test('the_face_stays_free_of_the_bar', async () => {
  await app(390, 844);
  officeControls.moved({ level: 'person', person: idOf('frontend') });
  await listen();
  await settle();

  const top = bar().getBoundingClientRect().top;
  await vi.waitFor(() =>
    expect(Math.abs(layout.footSpace - (window.innerHeight - top))).toBeLessThanOrEqual(1),
  );
  const last = fake.office.cover.mock.calls.at(-1)![0];
  expect(last.bottom).toBe(layout.footSpace);
});

test.for([1440, 390])('radio_lines_stay_as_wide_as_the_row_and_low %s', async (width) => {
  await app(width);
  officeControls.moved({ level: 'person', person: idOf('allrounder') });
  await settle();
  const before = bar().getBoundingClientRect().width;

  await listen();
  await settle();

  expect(bar().getBoundingClientRect().width).toBeLessThanOrEqual(Math.max(before, 360) + 24);
  expect(document.querySelector('.radio')!.getBoundingClientRect().height).toBeLessThan(70);
});

test('the_radio_lines_stay_inside_a_small_bar', async () => {
  await app(1000, 800);
  officeControls.moved({ level: 'person', person: idOf('frontend') });
  await listen();
  layout.openPanel('log');
  await settle();

  const box = bar().getBoundingClientRect();
  for (const part of document.querySelectorAll('.radio :is(p, .volume, input, button)')) {
    const { left, right } = part.getBoundingClientRect();
    expect(left, part.outerHTML).toBeGreaterThanOrEqual(box.left + 8);
    expect(right, part.outerHTML).toBeLessThanOrEqual(box.right - 8);
  }
});

test('a_phone_keeps_its_five_buttons_in_the_row', async () => {
  await app(390, 844);
  await settle();

  await expect.element(button('Räume')).toBeVisible();
  await expect.element(button('Mehr')).not.toBeInTheDocument();
});

test('a_running_radio_is_one_line_away_from_its_person', async () => {
  await app(1440);
  officeControls.moved({ level: 'person', person: idOf('frontend') });
  await listen(idOf('frontend'));
  await settle();
  await expect.element(page.getByRole('slider', { name: 'Lautstärke' })).toBeVisible();

  officeControls.moved({ level: 'overview' });
  await settle();

  await expect.element(page.getByRole('slider')).not.toBeInTheDocument();
  expect(document.querySelector('.radio')!.getBoundingClientRect().height).toBeLessThan(48);
});

test('a_silent_station_is_said_in_that_line', async () => {
  station.address = 'data:audio/wav;base64,AAAA';
  await app(1440);
  radio.play(idOf('frontend'));
  await settle();

  await expect.element(page.getByText('antwortet nicht')).toBeVisible();
  await expect.element(button('Noch einmal')).not.toBeInTheDocument();
});

test('the_trail_stands_below_a_strip_beside_the_chat', async () => {
  await app(1180);
  officeControls.moved({ level: 'room', room: 'dev' });
  layout.closeSheet();
  layout.openChat(null);
  await settle();
  const nav = document.querySelector<HTMLElement>('nav[aria-label="Zoomstufe"]')!;
  const without = nav.offsetTop;

  layout.stripSpace = 40;

  await expect.poll(() => nav.offsetTop).toBe(without + 40);
  layout.stripSpace = 0;
});

test('nobody_offers_the_talk_that_is_open', async () => {
  await app(1440);
  await walking();
  layout.openChat({ kind: 'person', id: idOf('allrounder') });
  await settle();

  await expect.element(button(/Mit Kai reden/)).not.toBeInTheDocument();
});
