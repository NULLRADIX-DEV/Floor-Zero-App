import axe from 'axe-core';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { createRawSnippet, tick } from 'svelte';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { live } from '../src/api/live.svelte';
import { layout } from '../src/frame/layout.svelte';
import { setMotion } from '../src/motion/timing';
import Acts from '../src/office/ui/Acts.svelte';
import Greeting from '../src/office/ui/Greeting.svelte';
import Loading from '../src/office/ui/Loading.svelte';
import { officeControls } from '../src/office/ui/officeState.svelte';
import StreamSwitch, { streamEntries } from '../src/office/ui/StreamSwitch.svelte';
import Trail from '../src/office/ui/Trail.svelte';
import ViewSwitch, { viewEntries } from '../src/office/ui/ViewSwitch.svelte';
import Menu from '../src/parts/Menu.svelte';
import { panel } from '../src/views/room';
import Room from '../src/views/room/Room.svelte';
import { deskPlace } from '../src/office/labels/deskPlace';
import { sampleCompany } from '../src/sample/company';
import { ceoId } from '../src/office/state';
import '../src/look/base.css';
import { forgetLastClick, setGuard } from './support/clicks';
import { calm } from './support/frames';
import { pushingSample } from './support/pushing';

const office = { go: vi.fn(), view: vi.fn(), streams: vi.fn(), act: vi.fn() };
const changed = vi.fn();
const stage = () => ({
  update() {},
  cover() {},
  look() {},
  where: () => null,
  pause() {},
  destroy() {},
});
let disconnect = () => {};

beforeEach(async () => {
  await page.viewport(1440, 900);
  // the parts alone have no App that measures the window
  layout.width = 1440;
  setMotion(false);
  setGuard(0);
  forgetLastClick();
  disconnect = officeControls.connect(office);
  officeControls.onchange = changed;
});

afterEach(() => {
  layout.close();
  layout.close();
  layout.stripSpace = 0;
  officeControls.restore({ view: 'solid', streams: true });
  officeControls.moved({ level: 'overview' });
  officeControls.meet(null);
  officeControls.onchange = undefined;
  disconnect();
  live.stop();
  setGuard(undefined);
  vi.clearAllMocks();
});

const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const trail = () => page.getByRole('navigation', { name: 'Zoomstufe' });
const steps = () =>
  [...document.querySelectorAll('nav[aria-label="Zoomstufe"] button')].map((step) =>
    step.textContent!.trim(),
  );
const sheet = () => document.querySelector('[data-part="sheet"]')!;
const idOf = (role: string) =>
  [...live.section('people').values()].find((person) => person.role === role)!.id;

async function people(): Promise<void> {
  live.start(pushingSample().source);
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
}

async function app(): Promise<void> {
  live.start(pushingSample().source);
  await render(App, { panels: [panel], mount: stage });
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  await calm();
}

test('switch_tells_the_office_once', async () => {
  await render(ViewSwitch);
  await render(StreamSwitch);

  await expect.element(button('3D')).toHaveAttribute('aria-pressed', 'true');
  await button('Punkte').click();
  await button('Punkte').click();

  expect(office.view.mock.calls).toEqual([['dots']]);
  await expect.element(button('Punkte')).toHaveAttribute('aria-pressed', 'true');
  expect(changed.mock.calls).toEqual([[{ view: 'dots', streams: true }]]);

  await page.getByRole('switch', { name: 'Nachrichten' }).click();

  expect(office.streams.mock.calls).toEqual([[false]]);
  expect(changed).toHaveBeenLastCalledWith({ view: 'dots', streams: false });

  officeControls.viewed('solid');

  await expect.element(button('3D')).toHaveAttribute('aria-pressed', 'true');
  expect(office.view).toHaveBeenCalledTimes(1);
  expect(changed).toHaveBeenLastCalledWith({ view: 'solid', streams: false });
});

test('trail_leads_back_step_by_step', async () => {
  await people();
  await render(Trail);

  await expect.element(trail()).not.toBeInTheDocument();
  officeControls.moved({ level: 'person', person: idOf('allrounder') });

  await expect.element(button('Kai Nowak')).toHaveAttribute('aria-current', 'page');
  expect(steps()).toEqual(['Übersicht', 'Entwicklung', 'Kai Nowak']);
  await button('Entwicklung').click();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'room', room: 'dev' });
  await button('Übersicht').click();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'overview' });
  await expect.element(trail()).not.toBeInTheDocument();
});

test('floor_is_only_part_of_the_dotted_trail', async () => {
  await render(Trail);
  officeControls.moved({ level: 'room', room: 'dev' });

  await expect.element(button('Entwicklung')).toBeVisible();
  expect(steps()).toEqual(['Übersicht', 'Entwicklung']);
  officeControls.viewed('dots');

  await expect.element(button('Etage')).toBeVisible();
  expect(steps()).toEqual(['Übersicht', 'Etage', 'Entwicklung']);
  await button('Etage').click();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'floor' });
});

test('acts_follow_the_place', async () => {
  const onfigure = vi.fn();
  await people();
  const kai = idOf('allrounder');
  await render(Acts, { onfigure });

  await expect.element(button('Laufen')).toBeVisible();
  await expect.element(button('Figur ändern')).not.toBeInTheDocument();
  expect(document.querySelector('.keys')).toBeNull();

  officeControls.moved({ level: 'person', person: kai });
  await button('Figur ändern').click();
  expect(onfigure).toHaveBeenCalledWith(kai);

  await button('Winken').click();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'walk' });
  expect(office.act).toHaveBeenLastCalledWith('wave');
  await button('Tanzen').click();
  expect(office.act).toHaveBeenLastCalledWith('dance');
  expect(office.go).toHaveBeenCalledTimes(1);

  const keys = page.elementLocator(document.querySelector('.keys')!);
  await expect.element(keys).toBeVisible();
  expect(document.querySelector('.keys')!.textContent).toContain('rennen');
  await expect
    .element(page.getByText('Tippe auf den Boden, um dorthin zu gehen.'))
    .not.toBeVisible();
  await button('Übersicht').click();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'overview' });
  expect(document.querySelector('.keys')).toBeNull();
});

test('greeting_opens_the_talk', async () => {
  await people();
  await render(Greeting);
  officeControls.meet(idOf('allrounder'));

  await expect.element(button(/reden/)).not.toBeInTheDocument();
  officeControls.moved({ level: 'walk' });
  officeControls.meet(idOf('allrounder'));
  await button(/Mit Kai reden/).click();

  expect(layout.chat?.target).toEqual({ kind: 'person', id: idOf('allrounder') });
});

test('room_lists_its_people_with_their_work', async () => {
  await app();
  officeControls.moved({ level: 'room', room: 'dev' });

  await expect.element(page.getByRole('heading', { name: 'Entwicklung' })).toBeVisible();
  const kai = page.getByRole('button', { name: /Kai Nowak/ });
  await expect.element(kai).toBeVisible();
  expect(sheet().textContent).toContain('Allrounder');
  expect(sheet().textContent).toContain('Ändert summe.cs');
  expect(sheet().textContent).toMatch(/\d Personen/);

  await page.getByText('Kai Nowak').click();
  expect(layout.chat?.target).toEqual({ kind: 'person', id: idOf('allrounder') });
});

test('message_to_a_room_reaches_its_lead', async () => {
  await app();
  officeControls.moved({ level: 'room', room: 'dev' });
  await button('Nachricht an das Team').click();
  expect(layout.chat?.target).toEqual({ kind: 'person', id: idOf('dev-manager') });

  officeControls.moved({ level: 'room', room: 'quality' });
  await expect.element(page.getByRole('heading', { name: 'Qualität' })).toBeVisible();
  await button('Nachricht an das Team').click();
  expect(layout.chat?.target).toEqual({ kind: 'person', id: idOf('cto') });
});

test('empty_room_says_so', async () => {
  await app();
  officeControls.moved({ level: 'room', room: 'server' });
  await expect.element(page.getByText('Gerade niemand hier.')).toBeVisible();
  await expect.element(button('Nachricht an das Team')).not.toBeInTheDocument();

  officeControls.moved({ level: 'room', room: 'freelance' });
  await expect.element(page.getByText('Plätze für Leute auf Zeit, gerade leer.')).toBeVisible();
});

test('rooms_can_be_reached_without_the_picture', async () => {
  await app();
  await render(Acts);
  await button('Räume').click();

  await expect.element(page.getByRole('heading', { name: 'Räume' })).toBeVisible();
  await page.getByText('Entwicklung', { exact: true }).click();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'room', room: 'dev' });
  await expect.element(page.getByRole('heading', { name: 'Entwicklung' })).toBeVisible();

  await page.elementLocator(sheet()).getByRole('button', { name: 'Räume', exact: true }).click();

  expect(office.go).toHaveBeenLastCalledWith({ level: 'overview' });
  await expect.element(page.getByRole('heading', { name: 'Räume' })).toBeVisible();

  officeControls.moved({ level: 'room', room: 'lead' });
  await expect.element(page.getByRole('heading', { name: 'Leitung' })).toBeVisible();
  officeControls.moved({ level: 'overview' });
  await expect.element(page.getByRole('heading', { name: 'Leitung' })).not.toBeInTheDocument();
  expect(layout.sheet).toBeNull();
});

test('narrow_window_keeps_every_control', async () => {
  await wide(390, 844);
  await people();
  await render(Menu, {
    label: 'Ansichten',
    entries: [...viewEntries(), ...streamEntries()],
  });
  await render(Acts, { onfigure: () => {} });
  await render(Trail);
  officeControls.moved({ level: 'person', person: idOf('allrounder') });
  await calm();

  const inRow = [...document.querySelectorAll<HTMLElement>('.bar button')].filter((one) =>
    one.checkVisibility({ visibilityProperty: true }),
  );
  for (const one of inRow) {
    const { left, right, bottom } = one.getBoundingClientRect();
    expect(left).toBeGreaterThanOrEqual(0);
    expect(right).toBeLessThanOrEqual(390);
    expect(bottom).toBeLessThanOrEqual(844);
  }
  await button('Mehr').click();
  const offered = [
    ...inRow,
    ...document.querySelectorAll<HTMLElement>('.bar [role="menuitem"]'),
  ].map((one) => one.textContent!.trim());
  for (const name of ['Laufen', 'Winken', 'Tanzen', 'Übersicht', 'Räume', 'Figur ändern'])
    expect(offered).toContain(name);
  await userEvent.keyboard('{Escape}');

  await button('Ansichten').click();
  await page.getByRole('menuitem', { name: /Punkte/ }).click();
  expect(office.view).toHaveBeenLastCalledWith('dots');
  expect(viewEntries().map(({ note }) => note)).toEqual([undefined, '✓']);
  expect(streamEntries()[0]!.note).toBe('an');
  streamEntries()[0]!.onclick();
  expect(office.streams).toHaveBeenLastCalledWith(false);
});

test('short_start_shows_no_loading', async () => {
  setGuard(undefined);
  const view = await render(Loading, { ready: false });
  const line = page.getByText('Das Büro wird aufgebaut');

  await expect.element(line).toBeInTheDocument();
  // the test moves the time of its wait itself
  const [wait] = line.element().getAnimations();
  wait!.pause();
  for (const [time, shown] of [
    [0, false],
    [500, false],
    [2500, true],
  ] as const) {
    wait!.currentTime = time;
    expect(line.element().checkVisibility({ visibilityProperty: true })).toBe(shown);
  }
  await view.rerender({ ready: true });
  await expect.element(line).not.toBeInTheDocument();
});

test('controls_work_with_the_keyboard', async () => {
  await render(ViewSwitch);
  await render(StreamSwitch);
  await render(Acts);

  await userEvent.tab();
  await userEvent.tab();
  await userEvent.keyboard('{Enter}');
  expect(office.view).toHaveBeenLastCalledWith('dots');
  await userEvent.tab();
  await userEvent.keyboard(' ');
  expect(office.streams).toHaveBeenLastCalledWith(false);
  await userEvent.tab();
  await userEvent.keyboard('{Enter}');
  expect(office.go).toHaveBeenLastCalledWith({ level: 'walk' });
});

test('controls_have_no_barriers', async () => {
  await app();
  await render(ViewSwitch);
  await render(StreamSwitch);
  await render(Trail);
  await render(Acts, { onfigure: () => {} });
  await render(Greeting);
  await render(Loading, { ready: false });
  officeControls.moved({ level: 'walk' });
  officeControls.meet(idOf('allrounder'));
  await expect.element(button(/Mit Kai reden/)).toBeVisible();
  officeControls.moved({ level: 'room', room: 'dev' });
  await expect.element(page.getByRole('heading', { name: 'Entwicklung' })).toBeVisible();
  await calm();

  const { violations } = await axe.run(document.body, { rules: { region: { enabled: false } } });
  expect(violations.map(({ id, nodes }) => `${id}: ${nodes.map((n) => n.html).join()}`)).toEqual(
    [],
  );
});

test('room_sheet_opens_by_itself_only_when_asked', async () => {
  await app();
  layout.width = 390;
  officeControls.moved({ level: 'room', room: 'dev' });
  expect(layout.sheet).toBeNull();

  officeControls.go({ level: 'room', room: 'dev' }, true);
  expect(layout.sheet).toBe('room');
  officeControls.moved({ level: 'room', room: 'lead' });
  expect(layout.sheet).toBe('room');
  layout.width = 1440;
});

test('a_hand_on_the_camera_counts_until_the_next_move', () => {
  officeControls.steer();
  expect(officeControls.steered).toBe(true);
  officeControls.go({ level: 'overview' });
  expect(officeControls.steered).toBe(false);
});

test('leaving_a_room_goes_home_of_the_view', () => {
  officeControls.viewed('dots');
  officeControls.leaveRoom();
  expect(office.go).toHaveBeenLastCalledWith({ level: 'floor' });
});

test('trail_calls_the_ceo_du', async () => {
  await render(Trail);
  officeControls.moved({ level: 'person', person: ceoId });

  await expect.element(button('Du')).toHaveAttribute('aria-current', 'page');
  expect(steps()).toEqual(['Übersicht', 'CEO', 'Du']);
});

test('bars_tell_the_frame_how_far_they_reach', async () => {
  await people();
  const trailView = await render(Trail);
  const acts = await render(Acts);
  const bar = () => document.querySelector('.bar')!.getBoundingClientRect();

  await expect.poll(() => layout.footSpace).toBe(Math.round(window.innerHeight - bar().top));
  expect(layout.headSpace).toBe(0);
  officeControls.moved({ level: 'room', room: 'dev' });
  await expect.poll(() => layout.headSpace).toBe(100);
  officeControls.moved({ level: 'overview' });
  await expect.poll(() => layout.headSpace).toBe(0);

  await trailView.unmount();
  await acts.unmount();
  expect(layout.footSpace).toBe(0);
});

test('without_a_picture_only_the_rooms_stay', async () => {
  await render(Acts, { drawn: false });

  await expect.element(button('Räume')).toBeVisible();
  await expect.element(button('Laufen')).not.toBeInTheDocument();
  await expect.element(button('Übersicht')).not.toBeInTheDocument();
});

test('covered_bars_cannot_be_used', async () => {
  await page.viewport(390, 844);
  await app();
  await render(Acts);
  await render(Trail);
  const isInert = (selector: string) => document.querySelector(selector)!.hasAttribute('inert');
  const trailBar = 'nav[aria-label="Zoomstufe"]';
  officeControls.moved({ level: 'room', room: 'dev' });
  layout.openPanel('room');

  // the low sheet leaves the upper part, and with it the trail
  await expect.poll(() => isInert('.acts')).toBe(true);
  expect(isInert(trailBar)).toBe(false);

  layout.openChat(null);
  await expect.poll(() => isInert(trailBar)).toBe(true);
});

test('a_closed_room_sheet_stays_closed_in_its_room', async () => {
  await app();
  officeControls.moved({ level: 'room', room: 'dev' });
  layout.closeSheet();
  officeControls.moved({ level: 'room', room: 'dev' });
  expect(layout.sheet).toBeNull();
});

const bar = () => document.querySelector<HTMLElement>('.bar')!;
const touching = (one: Element, other: Element) => {
  const a = one.getBoundingClientRect();
  const b = other.getBoundingClientRect();
  return a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
};
const focusOn = (name: string | RegExp) => (button(name).element() as HTMLElement).focus();

async function wide(width: number, height = 900): Promise<void> {
  await page.viewport(width, height);
  layout.width = width;
}

test.for([1180, 1300])('greeting_keeps_off_the_buttons_beside_the_chat %s', async (width) => {
  await wide(width);
  await people();
  await render(Acts);
  await render(Greeting);
  layout.openChat(null);
  officeControls.moved({ level: 'walk' });
  officeControls.meet(idOf('allrounder'));
  await expect.element(button(/Mit Kai reden/)).toBeVisible();
  await calm();

  expect(touching(button(/Mit Kai reden/).element(), bar())).toBe(false);
});

test('focus_stays_when_the_trail_goes', async () => {
  await render(Acts);
  await render(Trail);
  officeControls.moved({ level: 'person', person: ceoId });
  await expect.element(button('Du')).toBeVisible();

  focusOn('CEO');
  officeControls.moved({ level: 'room', room: 'ceo' });
  await tick();
  expect(document.activeElement?.textContent?.trim()).toBe('CEO');

  trail().getByRole('button', { name: 'Übersicht' }).element().focus();
  await userEvent.keyboard('{Enter}');
  await expect.element(trail()).not.toBeInTheDocument();
  await expect.element(button('Laufen')).toHaveFocus();
});

test('focus_stays_when_the_greeting_goes', async () => {
  await people();
  await render(Acts);
  await render(Greeting);
  officeControls.moved({ level: 'walk' });
  officeControls.meet(idOf('allrounder'));
  await expect.element(button(/Mit Kai reden/)).toBeVisible();

  focusOn(/Mit Kai reden/);
  officeControls.meet(null);

  await expect.element(button('Laufen')).toHaveFocus();
});

test('focus_stays_when_the_figure_button_goes', async () => {
  await render(Acts, { onfigure: () => {} });
  officeControls.moved({ level: 'person', person: ceoId });
  await expect.element(button('Figur ändern')).toBeVisible();

  focusOn('Figur ändern');
  officeControls.moved({ level: 'overview' });

  await expect.element(button('Laufen')).toHaveFocus();
});

test('restoring_tells_the_office_and_stores_nothing', () => {
  officeControls.restore({ view: 'dots', streams: false });

  expect(office.view.mock.calls).toEqual([['dots']]);
  expect(office.streams.mock.calls).toEqual([[false]]);
  expect(changed).not.toHaveBeenCalled();
});

test('nobody_is_near_after_the_walk', () => {
  officeControls.moved({ level: 'walk' });
  officeControls.meet('p1');
  officeControls.moved({ level: 'walk' });
  expect(officeControls.nearby).toBe('p1');

  officeControls.moved({ level: 'overview' });
  expect(officeControls.nearby).toBeNull();
});

const settingsToo = () => {
  layout.panels = [panel, { ...panel, id: 'settings', title: 'Einstellungen' }];
};

test('leaving_a_room_keeps_another_sheet', () => {
  settingsToo();
  layout.width = 1440;
  officeControls.moved({ level: 'room', room: 'dev' });
  layout.openPanel('settings');
  officeControls.moved({ level: 'overview' });

  expect(layout.sheet).toBe('settings');
});

test('a_room_never_replaces_another_sheet', () => {
  settingsToo();
  layout.width = 1440;
  layout.openPanel('settings');

  officeControls.moved({ level: 'room', room: 'dev' });
  expect(layout.sheet).toBe('settings');
  officeControls.go({ level: 'room', room: 'lead' }, true);
  expect(layout.sheet).toBe('settings');
  officeControls.rooms();
  expect(layout.sheet).toBe('room');
});

test('a_dropped_office_hears_nothing', () => {
  disconnect();
  officeControls.go({ level: 'walk' });
  officeControls.choose('dots');

  expect(office.go).not.toHaveBeenCalled();
  expect(office.view).not.toHaveBeenCalled();
});

test('acts_stand_beside_the_open_chat', async () => {
  await wide(1440);
  await render(Acts);
  layout.openChat(null);
  await calm();

  expect(layout.dockSpace).toBeGreaterThan(0);
  await expect
    .poll(() => bar().getBoundingClientRect().right)
    .toBeLessThanOrEqual(1440 - layout.dockSpace);
});

test('trail_stands_below_the_strips', async () => {
  await wide(1000);
  await render(Trail);
  officeControls.moved({ level: 'room', room: 'dev' });
  await expect.element(trail()).toBeInTheDocument();
  const nav = trail().element() as HTMLElement;
  const without = nav.offsetTop;

  layout.stripSpace = 40;

  await expect.poll(() => nav.offsetTop).toBe(without + 40);
});

test('room_lists_its_people_by_desk', async () => {
  const company = sampleCompany();
  company.sections.people.reverse();
  live.start(pushingSample(company).source);
  officeControls.moved({ level: 'room', room: 'dev' });
  await render(Room);

  const byDesk = company.sections.people
    .map(({ name, role, team }) => ({ name, ...deskPlace(role, team) }))
    .filter(({ room }) => room === 'dev')
    .sort((one, other) => one.order - other.order)
    .map(({ name }) => name);
  expect(byDesk.length).toBeGreaterThan(1);
  const shown = () =>
    [...document.querySelectorAll('.cells > span:first-child')].map((name) => name.textContent);
  await expect.poll(shown).toEqual(byDesk);
});

test('acts_offer_to_listen_to_the_person', async () => {
  const listening = createRawSnippet((person: () => string | null) => ({
    render: () => `<button type="button">Mithören ${person()}</button>`,
  }));
  officeControls.moved({ level: 'person', person: ceoId });
  await render(Acts, { listening });

  await expect.element(button(`Mithören ${ceoId}`)).toBeVisible();
});

test('trail_takes_a_person_named_like_a_room', async () => {
  const company = sampleCompany();
  const kai = company.sections.people.findIndex(({ role }) => role === 'allrounder');
  const named = { ...company.sections.people[kai]!, name: 'Entwicklung' };
  company.sections.people[kai] = named;
  live.start(pushingSample(company).source);
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  await render(Trail);
  officeControls.moved({ level: 'person', person: named.id });

  await expect.poll(steps).toEqual(['Übersicht', 'Entwicklung', 'Entwicklung']);
});

test('view_switch_takes_a_full_touch', async () => {
  await render(ViewSwitch);
  const solid = button('3D').element();
  const { left, top, width, height } = solid.getBoundingClientRect();
  const half = 17;

  for (const y of [top + height / 2 - half, top + height / 2 + half])
    expect(document.elementFromPoint(left + width / 2, y)).toBe(solid);
});

const rows = () => {
  const shown = [...bar().querySelectorAll('button')].filter((one) =>
    one.checkVisibility({ visibilityProperty: true }),
  );
  return new Set(shown.map((one) => Math.round(one.getBoundingClientRect().top))).size;
};

test('narrow_bar_stands_in_one_row', async () => {
  await wide(390, 844);
  await render(Acts, { onfigure: () => {} });
  officeControls.moved({ level: 'person', person: ceoId });
  await calm();

  await expect.poll(rows).toBe(1);
});

test('nobody_who_left_keeps_a_figure_button', async () => {
  await people();
  await render(Acts, { onfigure: () => {} });
  officeControls.moved({ level: 'person', person: 'gone' });

  await expect.element(button('Laufen')).toBeVisible();
  await expect.element(button('Figur ändern')).not.toBeInTheDocument();
});

test('greeting_keeps_off_the_buttons_of_a_phone', async () => {
  await wide(390, 844);
  await people();
  await render(Acts);
  await render(Greeting);
  officeControls.moved({ level: 'walk' });
  officeControls.meet(idOf('allrounder'));
  await expect.element(button(/Mit Kai reden/)).toBeVisible();
  await calm();

  expect(touching(button(/Mit Kai reden/).element(), bar())).toBe(false);
});

test('acts_keep_inside_the_room_the_chat_leaves', async () => {
  await wide(820, 1000);
  await render(Acts, { onfigure: () => {} });
  layout.openChat(null);
  officeControls.moved({ level: 'person', person: ceoId });
  await expect.element(button('Laufen')).toBeVisible();
  await calm();

  await expect.poll(rows).toBe(1);
  expect(bar().getBoundingClientRect().left).toBeGreaterThanOrEqual(16);
});

test('a_long_name_keeps_out_from_under_the_chat', async () => {
  const company = sampleCompany();
  const kai = company.sections.people.findIndex(({ role }) => role === 'allrounder');
  const named = {
    ...company.sections.people[kai]!,
    name: 'Maximiliane-Theodora Freifrau von Hohenlohe-Weißenburg',
  };
  company.sections.people[kai] = named;
  live.start(pushingSample(company).source);
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  await wide(820, 1000);
  await render(Trail);
  layout.openChat(null);
  officeControls.moved({ level: 'person', person: named.id });
  await expect.element(button(named.name)).toBeVisible();
  await calm();

  const { right } = button(named.name).element().getBoundingClientRect();
  expect(right).toBeLessThanOrEqual(820 - layout.dockSpace);
});

test('the_radio_slot_is_drawn_without_a_person', async () => {
  const listening = createRawSnippet((person: () => string | null) => ({
    render: () => `<button type="button">Radio ${person()}</button>`,
  }));
  await render(Acts, { listening, drawn: false });

  await expect.element(button('Radio null')).toBeVisible();
});

test('a_taller_bar_tells_the_frame_again', async () => {
  await render(Acts);
  const reach = () => Math.round(window.innerHeight - bar().getBoundingClientRect().top);
  await expect.poll(() => layout.footSpace).toBe(reach());
  const before = reach();
  const line = document.createElement('div');
  line.style.cssText = 'flex-basis: 100%; height: 60px';

  bar().append(line);

  expect(reach()).toBeGreaterThan(before);
  await expect.poll(() => layout.footSpace).toBe(reach());
  line.remove();
});

test('two_bars_do_not_measure_each_other_in_circles', async () => {
  const failures: string[] = [];
  const note = (event: ErrorEvent) => {
    failures.push(event.message);
    event.preventDefault();
  };
  window.addEventListener('error', note);
  const taller = createRawSnippet(() => ({
    render: () => '<div style="flex-basis: 100%; height: 60px"></div>',
  }));

  await render(Acts);
  await render(Acts, { listening: taller });
  await new Promise((done) => setTimeout(done, 500));
  window.removeEventListener('error', note);

  expect(failures).toEqual([]);
});
