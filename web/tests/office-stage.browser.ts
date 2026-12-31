import axe from 'axe-core';
import { flushSync, tick } from 'svelte';
import { afterAll, afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { cdp, page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { live } from '../src/api/live.svelte';
import type { LiveSource } from '../src/api/source';
import type { LiveChange, PersonView, SaveOfficeRequest } from '../src/api/types.gen';
import { spoken } from '../src/frame/announce.svelte';
import { withOffice } from '../src/frame/keys';
import { layout } from '../src/frame/layout.svelte';
import { panels, type PanelEntry } from '../src/frame/panels';
import '../src/look/base.css';
import { fly } from '../src/motion/flights.svelte.js';
import Flights from '../src/motion/Flights.svelte';
import { pace } from '../src/motion/pace';
import { setMotion } from '../src/motion/timing';
import type { Office } from '../src/office/office';
import { ceoId } from '../src/office/state';
import { officeControls } from '../src/office/ui/officeState.svelte';
import { radio } from '../src/radio/radio.svelte';
import { sampleCompany, type Company } from '../src/sample/company';
import {
  loadOffice,
  openOfficeStage,
  type LoadOffice,
  type OfficeStage,
  type OfficeStageEvents,
} from '../src/stage/officeStage';
import { officeLost, stageStatus } from '../src/stage/stageStatus.svelte';
import { panel as chats } from '../src/views/chat';
import { changing } from '../src/views/figure/draft.svelte';
import { panel as log } from '../src/views/log';
import { panel as room } from '../src/views/room';
import { panel as settings } from '../src/views/settings';
import { click as clickAt, tap } from './support/cdpInput';
import { forgetLastClick, setGuard } from './support/clicks';
import { fakeOffice } from './support/fakeOffice';
import { calm, frames } from './support/frames';
import { held } from './support/held';
import { standIns } from './support/panels';
import { pushingSample } from './support/pushing';
import { ScriptedSource } from './support/scriptedSource';

const stored: SaveOfficeRequest = { style: 'solid', messages: true, volume: 0.5 };

function company(motion = false, office?: SaveOfficeRequest | null): Company {
  const sample = sampleCompany();
  const host = sample.sections.host.map((view) => ({ ...view, motion }));
  const kept = office === undefined ? stored : office;
  return {
    ...sample,
    sections: { ...sample.sections, host, office: kept ? [{ id: 'office', ...kept }] : [] },
  };
}

// the store is shared, the next test starts without it
function forgetState(): void {
  const source = new ScriptedSource();
  live.start(source);
  source.last.batch({ epoch: 'none', seq: 1, fresh: true, changes: [] });
  live.stop();
}

function reset(): void {
  layout.close();
  layout.close();
  layout.wide = false;
  officeControls.restore({ view: 'solid', streams: true });
  officeControls.moved({ level: 'overview' });
  officeControls.meet(null);
  changing.tried = undefined;
}

const withRole = (role: string): PersonView =>
  [...live.section('people').values()].find((person) => person.role === role)!;
const firstName = (role: string) => withRole(role).name.split(' ')[0]!;

describe('the stage of the office alone', () => {
  let stage: OfficeStage;
  let fake: ReturnType<typeof fakeOffice>;
  let events: OfficeStageEvents;
  const picked = vi.fn<OfficeStageEvents['picked']>();
  let kai = '';
  let other = '';

  beforeEach(async () => {
    layout.width = 1440;
    live.start(pushingSample().source);
    await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
    [kai, other] = [...live.section('people').keys()] as [string, string];
    fake = fakeOffice();
    events = { ready: vi.fn(), failed: vi.fn(), picked };
    const host = document.body.appendChild(document.createElement('div'));
    Object.assign(host.style, { position: 'fixed', inset: '0' });
    stage = openOfficeStage(fake.mount, host, false, events);
    flushSync();
  });

  afterEach(() => {
    picked.mockClear();
    stage.destroy();
    reset();
    live.stop();
    document.body.replaceChildren();
  });

  const look = (id: string | null) => stage.look(id === null ? null : { kind: 'person', id });
  const lastPlace = () => fake.office.go.mock.lastCall?.[0];

  test('office_starts_with_the_chosen_view_and_gets_the_state', () => {
    expect(fake.starts[0]).toMatchObject({ view: 'solid', streams: true, motion: false });
    expect(fake.office.update.mock.lastCall![0].people).toHaveLength(8);
  });

  test('desk_is_a_person_and_the_ceo_has_no_talk', () => {
    fake.tell().picked({ kind: 'desk', id: kai });
    expect(picked.mock.calls).toEqual([[{ kind: 'person', id: kai }]]);

    fake.tell().picked({ kind: 'person', id: ceoId });
    expect(lastPlace()).toEqual({ level: 'person', person: ceoId });
    expect(picked).toHaveBeenCalledTimes(1);

    officeControls.moved({ level: 'walk' });
    fake.office.go.mockClear();
    fake.tell().picked({ kind: 'person', id: ceoId });
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('closing_a_talk_goes_back', () => {
    officeControls.moved({ level: 'room', room: 'dev' });
    layout.openPanel('room');
    look(kai);
    expect(lastPlace()).toEqual({ level: 'person', person: kai });
    look(other);
    look(null);
    expect(lastPlace()).toEqual({ level: 'room', room: 'dev' });

    officeControls.moved({ level: 'walk' });
    fake.tell().nearby(kai);
    fake.office.go.mockClear();
    look(kai);
    look(null);
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('a_hand_on_the_camera_keeps_it_there', () => {
    look(kai);
    fake.tell().steered();
    fake.office.go.mockClear();
    look(null);
    expect(fake.office.go).not.toHaveBeenCalled();

    officeControls.moved({ level: 'overview' });
    look(kai);
    officeControls.go({ level: 'room', room: 'dev' });
    fake.office.go.mockClear();
    look(null);
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('covered_office_keeps_its_edges', () => {
    const free = { top: 64, right: 0, bottom: 100, left: 0 };
    stage.cover(free);
    stage.cover({ ...free, left: window.innerWidth });

    expect(fake.office.cover.mock.calls).toEqual([[free]]);
    expect(stage.where({ kind: 'person', id: kai })).toBeNull();
    stage.cover(free);
    expect(stage.where({ kind: 'person', id: kai })).not.toBeNull();
  });

  test('a_solid_view_leads_from_the_lost_floor_to_the_overview', () => {
    officeControls.choose('dots');
    officeControls.moved({ level: 'floor' });
    look(kai);
    officeControls.choose('solid');
    look(null);
    expect(lastPlace()).toEqual({ level: 'overview' });
  });

  test('a_closed_office_gets_no_more_state', async () => {
    const { source, push } = pushingSample();
    live.stop();
    live.start(source);
    await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
    stage.destroy();
    fake.office.update.mockClear();

    push({ name: 'people', items: [], removed: [kai] });
    await vi.waitFor(() => expect(live.section('people').has(kai)).toBe(false));
    flushSync();

    expect(fake.office.update).not.toHaveBeenCalled();
  });

  test('tried_look_reaches_the_office', () => {
    const tried = { ...fake.office.update.mock.lastCall![0].people[0]!.look, skin: 0.11 };
    changing.id = kai;
    changing.tried = tried;
    flushSync();

    const people = fake.office.update.mock.lastCall![0].people;
    expect(people.find((person) => person.id === kai)!.look).toEqual(tried);
  });

  test('gone_office_leaves_no_trail', () => {
    officeControls.moved({ level: 'room', room: 'dev' });
    stage.destroy();
    stage.destroy();

    expect(fake.office.destroy).toHaveBeenCalledTimes(1);
    expect(officeControls.place).toEqual({ level: 'overview' });
  });
});

interface Opened {
  source?: LiveSource;
  load?: LoadOffice;
  shown?: readonly PanelEntry[];
  width?: number;
  height?: number;
}

const withRoom = [...standIns, room];
const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const element = <T extends Element = HTMLElement>(selector: string) =>
  document.querySelector<T>(selector)!;
const strip = () => element('.strip')?.textContent?.trim() ?? '';
const planNames = () => [...document.querySelectorAll<HTMLElement>('.stage .plan button')];
const planName = (role: string) =>
  planNames().find((name) => name.textContent!.includes(withRole(role).name))!;

async function open({ source, load, shown, width = 1440, height = 900 }: Opened) {
  await page.viewport(width, height);
  live.start(source ?? pushingSample(company()).source);
  const view = await render(App, { panels: shown ?? withRoom, office: load });
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  await calm();
  return view;
}

async function mounted(
  options: Omit<Opened, 'load'> & { fake?: ReturnType<typeof fakeOffice> } = {},
) {
  const fake = options.fake ?? fakeOffice();
  await open({ ...options, load: fake.load });
  await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());
  return fake;
}

async function ready(options: Parameters<typeof mounted>[0] = {}) {
  const fake = await mounted(options);
  fake.tell().ready();
  await tick();
  await calm();
  return fake;
}

const places = (fake: ReturnType<typeof fakeOffice>) =>
  fake.office.go.mock.calls.map(([place]) => place);
const talk = (role: string) => layout.openChat({ kind: 'person', id: withRole(role).id });
const inPerson = (role: string) => ({ level: 'person', person: withRole(role).id });

async function settled(): Promise<void> {
  await tick();
  await calm();
}

describe('the office in the app', () => {
  beforeEach(() => {
    setMotion(false);
    setGuard(0);
    forgetLastClick();
  });

  afterEach(() => {
    reset();
    live.stop();
    stageStatus.told = false;
    vi.restoreAllMocks();
    forgetState();
  });

  test('menus_work_before_the_office_is_there', async () => {
    const fake = fakeOffice();
    let arrive!: () => void;
    const late = new Promise<void>((done) => (arrive = done));
    const load: LoadOffice = () => late.then(() => ({ mountOffice: fake.mount }));
    await open({ load });

    await userEvent.keyboard('2');
    await expect.element(page.getByRole('heading', { name: 'To-dos' })).toBeVisible();
    forgetLastClick();
    await userEvent.click(planName('allrounder'));
    expect(layout.chat?.target).toEqual({ kind: 'person', id: withRole('allrounder').id });
    await button('Punkte').click();
    expect(stageStatus.phase).toBe('loading');
    expect(planNames()).toHaveLength(8);
    expect(fake.mount).not.toHaveBeenCalled();

    arrive();
    await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());
    await settled();
    expect(fake.starts[0]).toMatchObject({ view: 'dots' });
    expect(fake.office.cover).toHaveBeenCalled();
    expect(places(fake)).toContainEqual(inPerson('allrounder'));
  });

  test('office_takes_over_from_the_plan', async () => {
    const fake = await mounted();
    const office = element('.stage .office');
    const own = document.createElement('button');
    own.id = `person-${withRole('allrounder').id}`;
    fake.hosts[0]!.append(own);

    expect(office.inert).toBe(true);
    expect(getComputedStyle(office).opacity).toBe('0');
    expect(document.querySelectorAll('.stage .plan')).toHaveLength(1);
    planName('allrounder').focus();

    fake.tell().ready();
    await settled();

    expect(office.inert).toBe(false);
    expect(getComputedStyle(office).opacity).toBe('1');
    expect(document.querySelectorAll('.stage .plan')).toHaveLength(0);
    expect(document.activeElement).toBe(own);
  });

  test.for(['at once', 'code missing', 'after it stood'] as const)(
    'failed_office_leaves_the_plan %s',
    async (when) => {
      const silenced = vi.spyOn(console, 'error').mockImplementation(() => {});
      const fake = fakeOffice();
      const { source, push } = pushingSample(company());
      if (when === 'code missing')
        fake.load.mockImplementation(() => Promise.reject(new Error('gone')));
      await open({ source, load: fake.load });
      if (when !== 'code missing') {
        await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());
        if (when === 'after it stood') fake.tell().ready();
        await settled();
        fake.tell().failed();
      }
      await vi.waitFor(() => expect(stageStatus.phase).toBe('failed'));
      await settled();

      expect(planNames()).toHaveLength(8);
      expect(document.querySelectorAll('.stage .office')).toHaveLength(0);
      expect(strip()).toContain(officeLost);
      expect(spoken.text).toContain(officeLost);
      expect(button('Punkte').elements()).toHaveLength(0);
      expect(button('Laufen').elements()).toHaveLength(0);
      forgetLastClick();
      await button('Räume').click();
      await expect.element(page.getByRole('heading', { name: 'Räume' })).toBeVisible();

      forgetLastClick();
      await button('Hinweis schließen').click();
      expect(strip()).not.toContain(officeLost);
      const host = [...live.section('host').values()][0]!;
      const phase = (next: typeof host.phase): LiveChange => ({
        name: 'host',
        items: [{ ...host, phase: next }],
        removed: [],
      });
      push(phase('noDatabase'));
      await vi.waitFor(() => expect(strip()).toContain('Datenbank'));
      push(phase('ready'));
      await settled();
      expect(strip()).not.toContain(officeLost);
      expect(fake.load).toHaveBeenCalledTimes(1);
      silenced.mockRestore();
    },
  );

  test('talk_opens_and_the_camera_follows', async () => {
    const fake = await ready();

    fake.tell().picked({ kind: 'person', id: withRole('backend').id });
    await settled();
    expect(layout.chat?.target).toEqual({ kind: 'person', id: withRole('backend').id });
    expect(places(fake).at(-1)).toEqual(inPerson('backend'));

    fake.tell().picked({ kind: 'desk', id: withRole('devops').id });
    await settled();
    expect(layout.chat?.target).toEqual({ kind: 'person', id: withRole('devops').id });
    expect(places(fake).at(-1)).toEqual(inPerson('devops'));
  });

  test('closing_leads_back', async () => {
    const fake = await ready();

    officeControls.go({ level: 'room', room: 'dev' });
    await settled();
    expect(layout.sheet).toBe('room');
    talk('backend');
    await settled();
    expect(places(fake).at(-1)).toEqual(inPerson('backend'));
    layout.closeChat();
    await settled();
    expect(places(fake).at(-1)).toEqual({ level: 'room', room: 'dev' });
    expect(layout.sheet).toBe('room');

    layout.closeSheet();
    talk('backend');
    await settled();
    layout.closeChat();
    await settled();
    expect(places(fake).at(-1)).toEqual({ level: 'room', room: 'dev' });
    expect(layout.sheet).toBeNull();

    officeControls.go({ level: 'overview' });
    talk('backend');
    await settled();
    layout.closeChat();
    await settled();
    expect(places(fake).at(-1)).toEqual({ level: 'overview' });

    officeControls.go({ level: 'walk' });
    fake.tell().nearby(withRole('backend').id);
    fake.office.go.mockClear();
    talk('backend');
    await settled();
    layout.closeChat();
    await settled();
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('own_camera_move_is_respected', async () => {
    const fake = await ready();

    talk('backend');
    await settled();
    fake.tell().steered();
    fake.office.go.mockClear();
    layout.closeChat();
    await settled();
    expect(fake.office.go).not.toHaveBeenCalled();

    talk('backend');
    await settled();
    await page
      .getByRole('navigation', { name: 'Zoomstufe' })
      .getByRole('button', { name: 'Entwicklung' })
      .click();
    fake.office.go.mockClear();
    layout.closeChat();
    await settled();
    expect(fake.office.go).not.toHaveBeenCalled();

    officeControls.go({ level: 'overview' });
    talk('backend');
    await settled();
    fake.tell().steered();
    talk('devops');
    await settled();
    layout.closeChat();
    await settled();
    expect(places(fake).at(-1)).toEqual({ level: 'overview' });
  });

  test('menu_and_office_show_the_same_person', async () => {
    const fake = await ready({ shown: [chats, log, room] });
    const way = () => page.getByRole('navigation', { name: 'Zoomstufe' }).element().textContent!;

    layout.wide = true;
    layout.openPanel('log');
    const inLog = page.getByTitle(/^Gespräch mit/).first();
    await inLog.click();
    await settled();
    const shown = layout.chat!.target!.id;
    expect(way()).toContain(live.section('people').get(shown)!.name);
    expect(places(fake).at(-1)).toEqual({ level: 'person', person: shown });

    layout.closeSheet();
    forgetLastClick();
    const topics = page.getByRole('navigation', { name: 'Themen' });
    await topics.getByRole('button', { name: new RegExp(withRole('devops').name) }).click();
    await settled();
    expect(layout.chat?.target?.id).toBe(withRole('devops').id);
    expect(way()).toContain(withRole('devops').name);
    expect(places(fake).at(-1)).toEqual(inPerson('devops'));

    forgetLastClick();
    await topics.getByRole('button', { name: 'Neues Thema' }).click();
    await settled();
    expect(places(fake).at(-1)).toEqual({ level: 'overview' });
    expect(layout.chat).not.toBeNull();

    fake.office.go.mockClear();
    element('header h1').setAttribute('tabindex', '-1');
    element('header h1').focus();
    await userEvent.keyboard('1');
    await settled();
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('leaving_plan_moves_no_camera', async () => {
    const fake = await mounted();
    talk('backend');
    await settled();
    fake.office.go.mockClear();
    fake.tell().ready();
    await settled();
    await frames(4);
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('late_code_mounts_nothing', async () => {
    const fake = fakeOffice();
    let arrive!: () => void;
    const late = new Promise<void>((done) => (arrive = done));
    const view = await open({
      load: () => late.then(() => ({ mountOffice: fake.mount })),
    });
    await view.unmount();
    arrive();
    await late;
    await settled();
    expect(fake.mount).not.toHaveBeenCalled();
    expect(stageStatus.phase).toBe('plan');
  });

  test('new_connection_keeps_the_office', async () => {
    const fake = await ready();
    talk('backend');
    await settled();
    fake.office.go.mockClear();

    live.stop();
    live.start(pushingSample(company()).source);
    await vi.waitFor(() => expect(live.section('people').size).toBe(8));
    await settled();

    expect(fake.mount).toHaveBeenCalledTimes(1);
    expect(fake.office.go).not.toHaveBeenCalled();
  });

  test('chosen_view_is_there_after_a_restart', async () => {
    const saves: SaveOfficeRequest[] = [];
    let kept: SaveOfficeRequest | null = stored;
    function saving(): LiveSource {
      const { source, push } = pushingSample(company(false, kept));
      return {
        follow: source.follow,
        call: async (name, request) => {
          if (name !== 'office.save') return source.call(name, request);
          kept = request as SaveOfficeRequest;
          saves.push(kept);
          push({ name: 'office', items: [{ id: 'office', ...kept }], removed: [] });
          return {} as never;
        },
      };
    }

    const first = await ready({ source: saving() });
    await button('Punkte').click();
    await vi.waitFor(() => expect(saves).toEqual([{ ...stored, style: 'dots' }]));
    expect(first.office.view).toHaveBeenLastCalledWith('dots');

    const again = async () => {
      document.body.replaceChildren();
      officeControls.restore({ view: 'solid', streams: true });
      return ready({ source: saving() });
    };
    live.stop();
    const second = await again();
    expect(second.starts[0]).toMatchObject({ view: 'dots' });
    expect(second.office.view).not.toHaveBeenCalled();
    expect(saves).toHaveLength(1);

    live.stop();
    forgetState();
    kept = null;
    const third = await again();
    expect(third.starts[0]).toMatchObject({ view: 'solid', streams: true });
    expect(saves).toHaveLength(1);
  });

  test('radio_volume_is_restored_and_saved', async () => {
    const saves: SaveOfficeRequest[] = [];
    const { source } = pushingSample(company(false, { ...stored, volume: 0.3 }));
    await ready({
      source: {
        follow: source.follow,
        call: async (name, request) => {
          if (name !== 'office.save') return source.call(name, request);
          saves.push(request as SaveOfficeRequest);
          return {} as never;
        },
      },
    });

    expect(radio.volume).toBe(0.3);
    expect(saves).toEqual([]);
    radio.turn(0.8);
    await vi.waitFor(() => expect(saves).toEqual([{ ...stored, volume: 0.8 }]));
  });

  test('motion_switch_reaches_the_office', async () => {
    const { source, push } = pushingSample(company(true));
    const fake = await ready({ source });
    expect(fake.starts[0]).toMatchObject({ motion: true });
    const host = [...live.section('host').values()][0]!;

    for (const motion of [false, true]) {
      push({ name: 'host', items: [{ ...host, motion }], removed: [] });
      await vi.waitFor(() => expect(fake.office.motion).toHaveBeenLastCalledWith(motion));
    }
    expect(fake.load).toHaveBeenCalledTimes(1);
    expect(fake.mount).toHaveBeenCalledTimes(1);
  });

  test('keys_of_the_office_stand_in_the_one_list', async () => {
    const fake = await mounted({ shown: [settings, room] });
    const { v, w, plus, left } = fake.keys;
    const runs = (key: typeof v) => key.run.mock.calls.map(([down]) => down);

    await userEvent.keyboard('v');
    expect(runs(v)).toEqual([]);
    fake.tell().ready();
    await settled();

    const listed = withOffice(stageStatus.officeKeys).map(({ key }) => key);
    expect(new Set(listed).size).toBe(listed.length);
    layout.openPanel('settings');
    const list = page.getByRole('definition');
    await expect.element(list.first()).toBeVisible();
    const caps = [
      ...page.getByRole('region', { name: 'Tasten' }).element().querySelectorAll('kbd'),
    ].map((cap) => cap.textContent);
    expect(caps).toContain('←');
    expect(caps).toContain('V');
    expect(caps).toHaveLength(listed.length);
    expect(new Set(caps).size).toBe(caps.length);
    layout.closeSheet();
    await settled();
    (document.activeElement as HTMLElement).blur();

    await userEvent.keyboard('v');
    expect(runs(v)).toEqual([true]);
    await userEvent.keyboard('{w>}');
    expect(runs(w)).toEqual([true]);
    await userEvent.keyboard('{/w}');
    expect(runs(w)).toEqual([true, false]);
    w.run.mockClear();
    await userEvent.keyboard('{Shift>}w{/Shift}');
    expect(runs(w)).toEqual([true, false]);

    // held while something opens: it is let go all the same
    w.run.mockClear();
    await userEvent.keyboard('{w>}');
    const dialog = document.body.appendChild(document.createElement('dialog'));
    dialog.showModal();
    await userEvent.keyboard('{/w}');
    expect(runs(w)).toEqual([true, false]);
    await userEvent.keyboard('v');
    expect(runs(v)).toEqual([true]);
    dialog.remove();

    await userEvent.click(element('footer input'));
    await userEvent.keyboard('v+');
    expect(runs(v)).toEqual([true]);
    expect(runs(plus)).toEqual([]);
    (document.activeElement as HTMLElement).blur();

    layout.openPanel('room');
    await settled();
    await userEvent.keyboard('{ArrowLeft}');
    expect(runs(left)).toEqual([]);
  });

  test('escape_goes_one_step_at_a_time', async () => {
    const fake = await ready();
    fake.keys.escape.run.mockImplementation(() => {
      const { level } = officeControls.place;
      if (level === 'person') officeControls.go({ level: 'room', room: 'dev' });
      else if (level === 'room') officeControls.go({ level: 'overview' });
    });
    officeControls.go({ level: 'room', room: 'dev' });
    await settled();
    talk('backend');
    await settled();
    const escape = async () => {
      forgetLastClick();
      await userEvent.keyboard('{Escape}');
      await settled();
    };

    await escape();
    expect([layout.chat, layout.sheet]).toEqual([null, 'room']);
    expect(officeControls.place).toEqual({ level: 'room', room: 'dev' });
    expect(fake.keys.escape.run).not.toHaveBeenCalled();
    await escape();
    expect(layout.sheet).toBe('room');
    expect(officeControls.place).toEqual({ level: 'overview' });
    await escape();
    expect(layout.sheet).toBeNull();
    expect(fake.keys.escape.run).not.toHaveBeenCalled();

    officeControls.go({ level: 'room', room: 'dev' }, false);
    await settled();
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', repeat: true }));
    expect(fake.keys.escape.run).not.toHaveBeenCalled();
    await escape();
    expect(fake.keys.escape.run).toHaveBeenCalledTimes(1);
  });

  const escapeOnce = async () => {
    forgetLastClick();
    await userEvent.keyboard('{Escape}');
    await settled();
  };
  const inRoomSheet = (role: string) =>
    [...document.querySelectorAll('[data-part="sheet"] .row')]
      .find((row) => row.textContent!.includes(withRole(role).name))!
      .querySelector<HTMLElement>('button')!;
  const openRoom = async () => {
    officeControls.rooms();
    officeControls.go({ level: 'room', room: 'dev' });
    await settled();
  };

  test.for([1440, 1180, 820])(
    'a_person_chosen_in_the_room_sheet_gets_the_focus %s',
    async (width) => {
      await ready({ width });
      // where the focus would go back to
      element('header h1').setAttribute('tabindex', '-1');
      element('header h1').focus();
      await openRoom();

      inRoomSheet('backend').focus();
      forgetLastClick();
      await userEvent.keyboard('{Enter}');
      await settled();

      expect(layout.sheet).toBeNull();
      expect(document.activeElement?.closest('[data-part="chat"]')).not.toBeNull();
    },
  );

  test('a_talk_from_the_office_closes_with_one_escape', async () => {
    const fake = await ready({ shown: [chats, room] });
    const picks = async () => fake.tell().picked({ kind: 'person', id: withRole('backend').id });
    const chooses = async () => {
      await openRoom();
      forgetLastClick();
      inRoomSheet('backend').click();
    };

    for (const from of [picks, chooses]) {
      officeControls.go({ level: 'overview' });
      await from();
      await settled();
      expect(layout.details.chat).toBeDefined();
      await escapeOnce();
      expect(layout.chat).toBeNull();
    }
  });

  test('a_chosen_room_leaves_the_office_to_see_on_a_phone', async () => {
    await ready({ width: 390, height: 844 });
    officeControls.rooms();
    await settled();
    await page.getByText('Entwicklung', { exact: true }).click();
    await settled();

    const sheet = element('[data-part="sheet"]').getBoundingClientRect();
    expect(sheet.top).toBeGreaterThan(844 * 0.4);
    expect(element('.acts').inert).toBe(true);
  });

  test('a_hidden_window_rests_the_office', async () => {
    const fake = await ready();
    const hidden = vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
    document.dispatchEvent(new Event('visibilitychange'));
    await settled();
    expect(fake.office.pause).toHaveBeenLastCalledWith(true);

    hidden.mockReturnValue(false);
    document.dispatchEvent(new Event('visibilitychange'));
    await settled();
    expect(fake.office.pause).toHaveBeenLastCalledWith(false);
  });

  test('what_was_chosen_before_the_settings_were_read_stays', async () => {
    const saves: SaveOfficeRequest[] = [];
    const { source } = pushingSample(company(false, { ...stored, volume: 0.3 }));
    const settings = held<void>();
    const late: LiveSource = {
      call: async (name, request) => {
        if (name !== 'office.save') return source.call(name, request);
        saves.push(request as SaveOfficeRequest);
        return {} as never;
      },
      follow(...given) {
        let stop = () => {};
        let isGone = false;
        void settings.promise.then(() => {
          if (!isGone) stop = source.follow(...given);
        });
        return () => {
          isGone = true;
          stop();
        };
      },
    };
    const fake = fakeOffice();
    await page.viewport(1440, 900);
    live.start(late);
    await render(App, { panels: withRoom, office: fake.load });
    await settled();

    await button('Punkte').click();
    radio.turn(0.8);
    settings.give();
    await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());

    expect(fake.starts[0]).toMatchObject({ view: 'dots' });
    expect(radio.volume).toBe(0.8);
    await vi.waitFor(() => expect(saves).toEqual([{ ...stored, style: 'dots', volume: 0.8 }]));
  });

  test('a_closed_app_saves_nothing_more', async () => {
    const saves: SaveOfficeRequest[] = [];
    const { source } = pushingSample(company());
    const fake = fakeOffice();
    const view = await open({
      load: fake.load,
      source: {
        follow: source.follow,
        call: async (name, request) => {
          if (name !== 'office.save') return source.call(name, request);
          saves.push(request as SaveOfficeRequest);
          return {} as never;
        },
      },
    });
    await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());

    officeControls.choose('dots');
    officeControls.stream(false);
    await view.unmount();
    // the second change waits for its turn
    await new Promise((done) => setTimeout(done, pace.saveEvery * 1000 + 300));

    expect(saves).toHaveLength(1);
  });

  test('a_talk_with_somebody_who_leaves_goes_back', async () => {
    const { source, push } = pushingSample(company());
    const fake = await ready({ source });
    talk('backend');
    await settled();

    push({ name: 'people', items: [], removed: [withRole('backend').id] });
    await vi.waitFor(() => expect(places(fake).at(-1)).toEqual({ level: 'overview' }));
  });

  test('keys_of_the_office_stay_quiet_under_a_covering_part', async () => {
    const fake = await ready({ width: 390, height: 844 });
    layout.openPanel('todos');
    await settled();

    await userEvent.keyboard('v');

    expect(layout.covers).toBe(true);
    expect(fake.keys.v.run).not.toHaveBeenCalled();
  });

  test.for([1180, 1280, 1366, 1440, 1700])('the_head_never_overlaps %s', async (width) => {
    await ready({ shown: panels, width, height: 800 });

    for (const chat of [false, true]) {
      if (chat) layout.openChat();
      await settled();
      await frames(3);
      const limit = width - layout.dockSpace;
      const header = element('header');
      const parts = [
        ...header.querySelectorAll<HTMLElement>(
          ':scope > .brand, :scope > .folded, :scope > nav, :scope > .end > *',
        ),
      ]
        .filter((part) => part.checkVisibility())
        .map((part) => part.getBoundingClientRect());
      for (const [index, box] of parts.entries()) {
        expect(box.right, `right edge, chat ${chat}`).toBeLessThanOrEqual(limit + 0.5);
        expect(box.height, `one line, chat ${chat}`).toBeLessThanOrEqual(64);
        for (const next of parts.slice(index + 1))
          expect(box.right, `overlap, chat ${chat}`).toBeLessThanOrEqual(next.left + 0.5);
      }
    }
  });
});

const lasting = { timeout: 90_000 };

describe('the real office in the app', lasting, () => {
  let office: Office | undefined;
  const catching: LoadOffice = async () => {
    const code = await loadOffice();
    return {
      mountOffice: (...given) => (office = code.mountOffice(...given)),
    };
  };

  beforeEach(() => {
    setMotion(false);
    setGuard(0);
    forgetLastClick();
  });

  afterEach(() => {
    reset();
    live.stop();
    stageStatus.told = false;
    office = undefined;
    forgetState();
  });

  // a touch would leave the pointer coarse for the files after this one
  afterAll(() => cdp().send('Emulation.setTouchEmulationEnabled', { enabled: false }));

  async function standing(options: Omit<Opened, 'load'> = {}) {
    await open({ shown: panels, ...options, load: catching });
    await vi.waitFor(() => expect(stageStatus.phase).toBe('ready'), { timeout: 40_000 });
    await settled();
  }

  const person = (role: string) => ({ kind: 'person' as const, id: withRole(role).id });
  const names = () => [
    ...document.querySelectorAll<HTMLElement>('.stage .office button.who.shown'),
  ];
  const nameFor = (role: string) =>
    document.querySelector<HTMLElement>(`.stage .office #person-${withRole(role).id}`)!;
  const middle = (box: DOMRect) => [box.x + box.width / 2, box.y + box.height / 2] as const;

  test('office_takes_over_from_the_plan_for_real', async () => {
    await standing();

    expect(document.querySelectorAll('.stage canvas')).toHaveLength(1);
    expect(document.querySelectorAll('.stage .plan')).toHaveLength(0);
    expect(element('.stage .office').inert).toBe(false);
  });

  test('click_on_a_person_in_the_picture_opens_the_talk', async () => {
    await standing();
    officeControls.go({ level: 'room', room: 'dev' }, false);
    await vi.waitFor(() => expect(office!.where(person('backend'))).not.toBeNull());
    await new Promise((done) => setTimeout(done, 500));

    await clickAt(...middle(office!.where(person('backend'))!));
    await vi.waitFor(() => expect(layout.chat?.target?.id).toBe(withRole('backend').id));
  });

  test('every_person_can_be_reached_with_the_keyboard', async () => {
    await standing();
    const reached = new Set<string>();
    element<HTMLElement>('header .end [data-control], header .end button').focus();
    for (let step = 0; step < 70; step += 1) {
      await userEvent.tab();
      const on = document.activeElement as HTMLElement;
      if (!on.closest('.stage .office')) continue;
      await frames(2);
      await expect
        .poll(() => on.checkVisibility({ opacityProperty: true }), { message: on.outerHTML })
        .toBe(true);
      reached.add(on.getAttribute('aria-label') ?? on.textContent!.trim());
    }
    const spoken = [...reached].join(' | ');
    for (const role of [
      'cto',
      'dev-manager',
      'allrounder',
      'backend',
      'frontend',
      'devops',
      'tester',
      'logic-reviewer',
    ])
      expect(spoken).toContain(withRole(role).name);
    expect(spoken).toContain('Du');
    expect(reached.size).toBeGreaterThan(9);

    nameFor('allrounder').focus();
    forgetLastClick();
    await userEvent.keyboard('{Enter}');
    await vi.waitFor(() => expect(layout.chat?.target?.id).toBe(withRole('allrounder').id));
    await settled();
    forgetLastClick();
    // a narrow chat shows its topics first
    await userEvent.keyboard('{Escape}');
    await settled();
    forgetLastClick();
    await userEvent.keyboard('{Escape}');
    await vi.waitFor(() => expect(layout.chat).toBeNull());
    await vi.waitFor(() => expect(document.activeElement).toBe(nameFor('allrounder')));
  });

  test('page_with_office_has_no_barriers', async () => {
    await standing();
    const check = async (place: string) => {
      await settled();
      await new Promise((done) => setTimeout(done, 600));
      const { violations } = await axe.run(document.body, {
        rules: { region: { enabled: false }, 'label-content-name-mismatch': { enabled: false } },
      });
      expect(
        violations.map(({ id, nodes }) => `${place} ${id}: ${nodes.map((n) => n.html).join()}`),
      ).toEqual([]);
    };

    await check('overview');
    officeControls.go({ level: 'room', room: 'dev' });
    await check('room');
    talk('backend');
    await check('talk');
    layout.closeChat();
    layout.closeSheet();
    officeControls.go({ level: 'walk' });
    await check('walking');
  });

  test.for([
    [390, 844],
    [820, 1180],
  ] as const)('touch_reaches_everything %s', async ([width, height]) => {
    await standing({ width, height });
    const at = async (control: Element) => {
      forgetLastClick();
      await tap(...middle(control.getBoundingClientRect()));
      await settled();
    };
    const byName = (name: string | RegExp) => button(name).elements()[0] as HTMLElement | undefined;

    await vi.waitFor(() => expect(names().length).toBeGreaterThan(0));
    await new Promise((done) => setTimeout(done, 500));
    await at(names().find((name) => name.id !== `person-${ceoId}`)!);
    await vi.waitFor(() => expect(layout.chat).not.toBeNull());
    await at(element('[data-part="chat"] [aria-label="Schließen"]'));
    expect(layout.chat).toBeNull();

    officeControls.go({ level: 'overview' });
    await settled();
    await new Promise((done) => setTimeout(done, 500));
    const roomName = () => element('.stage .office button.room.shown');
    await vi.waitFor(() => expect(roomName()).not.toBeNull());
    await at(roomName());
    await vi.waitFor(() => expect(officeControls.place.level).toBe('room'));
    if (width < 820) expect(layout.sheet).toBeNull();
    layout.closeSheet();
    await settled();
    await at(byName('Räume')!);
    expect(layout.sheet).toBe('room');
    layout.closeSheet();
    await settled();

    await at(element('header [aria-haspopup="menu"]'));
    await at(page.getByRole('menuitem', { name: /Punkte/ }).element());
    await vi.waitFor(() => expect(officeControls.view).toBe('dots'));

    await at(byName('Laufen')!);
    expect(officeControls.walking).toBe(true);
    await new Promise((done) => setTimeout(done, 500));
    // the camera follows the walking CEO, so the floor around him moves in the picture
    const picture = () => page.elementLocator(element('.stage canvas')).screenshot({ save: false });
    const before = await picture();
    await tap(width * 0.3, height / 2);
    await vi.waitFor(async () => expect(await picture()).not.toBe(before), { timeout: 10_000 });

    const controls = [
      ...document.querySelectorAll<HTMLElement>('header button, .acts button, footer input'),
    ].filter((control) => control.checkVisibility({ visibilityProperty: true }));
    for (const [index, control] of controls.entries()) {
      const box = control.getBoundingClientRect();
      expect(box.left).toBeGreaterThanOrEqual(0);
      expect(box.right).toBeLessThanOrEqual(width);
      for (const other of controls.slice(index + 1)) {
        const next = other.getBoundingClientRect();
        const clash =
          box.left < next.right - 0.5 &&
          next.left < box.right - 0.5 &&
          box.top < next.bottom - 0.5 &&
          next.top < box.bottom - 0.5;
        expect(clash, `${control.outerHTML} on ${other.outerHTML}`).toBe(false);
      }
    }
    const bar = element('.acts .bar').getBoundingClientRect();
    expect(layout.cover.bottom).toBeGreaterThanOrEqual(Math.floor(height - bar.top));
  });

  test('order_card_lands_on_the_desk_while_the_camera_moves', async () => {
    await page.viewport(640, 360);
    live.start(pushingSample(company(true)).source);
    await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
    setMotion(true);
    layout.width = 1440;
    await render(Flights);
    const host = document.body.appendChild(document.createElement('div'));
    Object.assign(host.style, { position: 'fixed', inset: '0' });
    const arrived = vi.fn();
    const stage = openOfficeStage((await loadOffice()).mountOffice, host, true, {
      ready: arrived,
      failed: vi.fn(),
      picked: vi.fn(),
    });
    await vi.waitFor(() => expect(arrived).toHaveBeenCalled(), { timeout: 40_000 });
    const desk = { kind: 'desk' as const, id: withRole('backend').id };
    await vi.waitFor(() => expect(stage.where(desk)).not.toBeNull(), { timeout: 5_000 });
    const start = stage.where(desk)!;

    stage.cover({ top: 0, right: 0, bottom: 0, left: 200 });
    await frames(2);
    const from = new DOMRect(10, 10, 120, 40);
    const to = () => stage.where(desk);
    fly({ key: 'card', from, to, look: 'card', centred: true, text: 'Auftrag' });
    let last: { card: DOMRect; goal: DOMRect } | null = null;
    const deadline = performance.now() + 10_000;
    do {
      await frames(1);
      const card = document.querySelector('.flights .card');
      if (!card) break;
      last = { card: card.getBoundingClientRect(), goal: stage.where(desk)! };
    } while (performance.now() < deadline);

    expect(document.querySelector('.flights .card')).toBeNull();
    const goal = last!.goal;
    expect(Math.hypot(goal.x - start.x, goal.y - start.y)).toBeGreaterThan(20);
    const [x, y] = middle(last!.card);
    const [deskX, deskY] = middle(goal);
    expect(Math.hypot(x - deskX, y - deskY), JSON.stringify([last, start])).toBeLessThanOrEqual(3);

    stage.cover({ top: 0, right: 0, bottom: 360 - 40, left: 0 });
    expect(stage.where(desk)).toBeNull();
    stage.destroy();
  });
});
