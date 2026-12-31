import { flushSync } from 'svelte';
import { afterEach, beforeAll, describe, expect, test, vi } from 'vitest';
import { cdp } from 'vitest/browser';
import '../src/look/base.css';
import type { Display } from '../src/office/loop';
import { openOffice, type OpenOffice, type Setup } from '../src/office/mount';
import { OfficeScene, type MakeView } from '../src/office/scene/scene';
import { Workshop } from '../src/office/scene/workshopClient';
import { Sim } from '../src/office/sim/sim';
import type { OfficeStart, ViewId } from '../src/office/office';
import { solidView } from '../src/office/views/solid/solid';
import type { OfficeState } from '../src/office/state';
import { buildOffice, shareBuiltOffice } from './support/builtOffice';
import { person } from './support/officePeople';

// frames that only come when the test says so
interface Invented extends Display {
  isHidden: boolean;
  readonly waiting: number;
  readonly watching: number;
  show(visible: boolean): void;
  tick(count?: number, after?: number): void;
}

function invented(): Invented {
  let next = 0;
  let time = 1000;
  const frames = new Map<number, (time: number) => void>();
  const watchers = new Set<() => void>();
  const screen: Invented = {
    isHidden: false,
    get waiting() {
      return frames.size;
    },
    get watching() {
      return watchers.size;
    },
    request: (frame) => (frames.set(++next, frame), next),
    cancel: (handle) => void frames.delete(handle),
    hidden: () => screen.isHidden,
    now: () => time,
    watch: (changed) => (watchers.add(changed), () => void watchers.delete(changed)),
    show(visible: boolean) {
      screen.isHidden = !visible;
      for (const changed of watchers) changed();
    },
    tick(count = 1, after = 1000 / 60) {
      for (let i = 0; i < count; i += 1) {
        time += after;
        const due = [...frames];
        frames.clear();
        for (const [, frame] of due) frame(time);
      }
    },
  };
  return screen;
}

const staff = (...roles: string[]): OfficeState => ({
  people: roles.map((role) => person(role)),
  ceo: person('ceo').look,
  plan: { title: 'acme/shop', steps: 4, done: 1 },
  doneToday: 2,
  needsYou: 0,
});

// before the first test, so no test sees the worker that builds it
beforeAll(buildOffice);

const open: OpenOffice[] = [];
afterEach(() => {
  for (const office of open.splice(0)) office.destroy();
  document.body.replaceChildren();
  vi.restoreAllMocks();
});

function mounted(start: Partial<OfficeStart> = {}, setup: Setup = {}) {
  const host = document.body.appendChild(document.createElement('div'));
  Object.assign(host.style, {
    position: 'fixed',
    left: '0',
    top: '0',
    width: '640px',
    height: '360px',
  });
  const events = {
    ready: vi.fn(),
    failed: vi.fn(),
    picked: vi.fn(),
    moved: vi.fn(),
    viewed: vi.fn(),
    steered: vi.fn(),
    nearby: vi.fn(),
  };
  const now = () => new Date('2026-06-01T12:00:00');
  const office = openOffice(
    host,
    events,
    { view: 'solid', motion: true, streams: true, now, ...start },
    setup,
  );
  open.push(office);
  return { host, events, office };
}

async function standing(
  state = staff('allrounder', 'backend'),
  start: Partial<OfficeStart> = {},
  load: 'shared' | 'fresh' = 'shared',
) {
  if (load === 'shared') shareBuiltOffice();
  const screen = invented();
  const made = mounted(start, { display: screen });
  made.office.update(state);
  await vi.waitFor(() => expect(screen.waiting).toBe(1), { timeout: 20_000 });
  screen.tick(2);
  return { ...made, screen };
}

const middle = (rect: DOMRect) => ({ x: rect.x + rect.width / 2, y: rect.y + rect.height / 2 });
const desk = { kind: 'desk', id: 'backend' } as const;
const backend = { kind: 'person', id: 'backend' } as const;

// the browser takes the context away, resolves when the office has heard of it
async function lose(office: OpenOffice) {
  const canvas = office.renderer!.domElement;
  const context = office.renderer!.getContext();
  const extension = context.getExtension('WEBGL_lose_context')!;
  const lost = new Promise((done) => canvas.addEventListener('webglcontextlost', done));
  extension.loseContext();
  await lost;
  // the browser allows a return only once the loss is done with
  await new Promise((done) => setTimeout(done, 50));
  return async () => {
    const back = new Promise((done) => canvas.addEventListener('webglcontextrestored', done));
    extension.restoreContext();
    await back;
  };
}

describe('mount', { timeout: 60_000 }, () => {
  test('office_gets_ready_and_says_so', async () => {
    const { events, host, screen } = await standing(undefined, {}, 'fresh');
    expect(events.ready).toHaveBeenCalledTimes(1);
    screen.tick(30);
    expect(events.ready).toHaveBeenCalledTimes(1);
    expect(events.failed).not.toHaveBeenCalled();
    expect(host.querySelectorAll('canvas')).toHaveLength(1);
    expect(host.textContent).toContain('backend');
  });

  test('person_and_desk_have_a_place', async () => {
    const { office, screen } = await standing();
    const figure = office.where(backend)!;
    const table = office.where(desk)!;
    for (const rect of [figure, table]) {
      expect(rect.width).toBeGreaterThan(3);
      expect(rect.x).toBeGreaterThan(0);
      expect(rect.right).toBeLessThan(640);
    }
    expect(
      Math.hypot(middle(figure).x - middle(table).x, middle(figure).y - middle(table).y),
    ).toBeLessThan(50);
    expect(office.where({ kind: 'person', id: 'ceo' })).not.toBeNull();
    expect(office.where({ kind: 'person', id: 'nobody' })).toBeNull();

    office.go({ level: 'room', room: 'dev' });
    screen.tick(20);
    const moving = office.where(backend)!;
    expect(moving.width).toBeGreaterThan(figure.width);

    office.cover({ top: 0, right: 0, bottom: 360, left: 0 });
    screen.tick(120);
    expect(office.where(backend)).toBeNull();
    office.pause(true);
    office.cover({ top: 0, right: 0, bottom: 0, left: 0 });
    expect(office.where(backend)).toBeNull();
  });

  test('update_before_ready_is_kept', async () => {
    const screen = invented();
    const { office } = mounted({}, { display: screen });
    office.update(staff('allrounder'));
    office.update(staff('backend'));
    await vi.waitFor(() => expect(screen.waiting).toBe(1), { timeout: 20_000 });
    screen.tick(2);
    expect(office.where(backend)).not.toBeNull();
    expect(office.where({ kind: 'person', id: 'allrounder' })).toBeNull();
  });

  test('third_view_can_be_added', async () => {
    const shares: number[] = [];
    const steps = vi.fn();
    const third: MakeView = () => ({
      id: 'third' as ViewId,
      ready: Promise.resolve(),
      spread: 1,
      share: (part) => void shares.push(part),
      step: steps,
      destroy: () => {},
    });
    const screen = invented();
    const { office } = mounted({}, { display: screen, views: [solidView, third] });
    office.update(staff('backend'));
    await vi.waitFor(() => expect(screen.waiting).toBe(1), { timeout: 20_000 });
    screen.tick(2);
    expect(shares.at(-1)).toBe(0);
    office.view('third' as ViewId);
    screen.tick(100);
    expect(shares.at(-1)).toBe(1);
    expect(steps).toHaveBeenCalled();
    expect(office.where(backend)).not.toBeNull();
  });

  test('view_can_turn_round_half_way', async () => {
    const { office, screen, events } = await standing();
    const before = office.where(desk)!;
    office.view('dots');
    expect(events.moved).toHaveBeenLastCalledWith({ level: 'floor' });
    // the dots are built in the background
    await vi.waitFor(
      () => {
        screen.tick();
        expect(office.where(desk)!.width).not.toBeCloseTo(before.width, 0);
      },
      { timeout: 30_000, interval: 20 },
    );
    screen.tick(30);
    let last = middle(office.where(desk)!);
    office.view('solid');
    let farthest = 0;
    for (let i = 0; i < 300; i += 1) {
      screen.tick();
      const at = middle(office.where(desk)!);
      farthest = Math.max(farthest, Math.hypot(at.x - last.x, at.y - last.y));
      last = at;
    }
    expect(farthest).toBeLessThan(6);
    expect(last.x).toBeCloseTo(middle(before).x, 0);
    expect(last.y).toBeCloseTo(middle(before).y, 0);
  });

  test('hidden_page_draws_nothing', async () => {
    const real = window.requestAnimationFrame.bind(window);
    const { office, events } = mounted();
    office.update(staff('backend'));
    await vi.waitFor(() => expect(events.ready).toHaveBeenCalled(), { timeout: 20_000 });
    const draw = vi.spyOn(office.renderer!, 'render');
    await vi.waitFor(() => expect(draw).toHaveBeenCalled());

    const later = window.setTimeout.bind(window);
    const wait = (time: number) => new Promise((done) => later(done, time));
    let hidden = true;
    vi.spyOn(document, 'hidden', 'get').mockImplementation(() => hidden);
    // no timer of any length from the moment of hiding, so a short look is enough
    const delayed = vi.spyOn(window, 'setTimeout');
    document.dispatchEvent(new Event('visibilitychange'));
    draw.mockClear();
    const frames = vi.spyOn(window, 'requestAnimationFrame');
    const messages = vi.spyOn(Worker.prototype, 'postMessage');
    const timers = vi.spyOn(window, 'setInterval');
    await wait(500);
    expect(delayed).not.toHaveBeenCalled();
    expect(draw).not.toHaveBeenCalled();
    expect(frames).not.toHaveBeenCalled();
    expect(messages).not.toHaveBeenCalled();
    expect(timers).not.toHaveBeenCalled();

    hidden = false;
    document.dispatchEvent(new Event('visibilitychange'));
    await vi.waitFor(() => expect(draw).toHaveBeenCalled(), { timeout: 10_000 });
    office.pause(true);
    draw.mockClear();
    frames.mockClear();
    await wait(200);
    expect(draw).not.toHaveBeenCalled();
    expect(frames).not.toHaveBeenCalled();
  });

  test('pause_stops_the_loading_too', async () => {
    const screen = invented();
    shareBuiltOffice();
    const answered = vi.spyOn(Workshop.prototype, 'office');
    const { office, events } = mounted({}, { display: screen });
    office.pause(true);
    const frames = vi.spyOn(window, 'requestAnimationFrame');
    await answered.mock.results[0]!.value;
    // a loading that goes on asks for its first frame at once
    await new Promise((done) => setTimeout(done, 500));
    expect(frames).not.toHaveBeenCalled();
    expect(screen.waiting).toBe(0);
    office.pause(false);
    await vi.waitFor(() => expect(screen.waiting).toBe(1), { timeout: 20_000 });
    screen.tick();
    expect(events.ready).toHaveBeenCalled();
  });

  test('a_hidden_page_stops_the_loading_too', async () => {
    let hidden = true;
    vi.spyOn(document, 'hidden', 'get').mockImplementation(() => hidden);
    const rest = vi.spyOn(OfficeScene.prototype, 'rest');
    const screen = invented();
    screen.isHidden = true;
    mounted({}, { display: screen });
    expect(rest.mock.lastCall).toEqual([true]);
    hidden = false;
    document.dispatchEvent(new Event('visibilitychange'));
    expect(rest.mock.lastCall).toEqual([false]);
  });

  test('coming_back_shows_the_present', async () => {
    const { office, screen } = await standing(staff('backend'));
    const atDesk = middle(office.where(backend)!);
    office.pause(true);
    office.update({ ...staff('backend'), people: [person('backend', { activity: 'free' })] });
    screen.tick(1, 60_000);
    office.pause(false);
    screen.tick();
    const back = middle(office.where(backend)!);
    expect(Math.hypot(back.x - atDesk.x, back.y - atDesk.y)).toBeGreaterThan(20);
    screen.tick(60);
    const later = middle(office.where(backend)!);
    expect(Math.hypot(later.x - back.x, later.y - back.y)).toBeLessThan(3);
  });

  test('motion_off_draws_only_on_change', async () => {
    const { office, screen } = await standing(staff('backend'), { motion: false });
    await new Promise((done) => setTimeout(done, 300));
    screen.tick(120);
    const draw = vi.spyOn(office.renderer!, 'render');
    screen.tick(180);
    expect(draw).not.toHaveBeenCalled();
    office.go({ level: 'room', room: 'dev' });
    screen.tick(60);
    expect(draw.mock.calls.length).toBeGreaterThan(0);
    expect(draw.mock.calls.length).toBeLessThan(30);
    draw.mockClear();
    screen.tick(120);
    expect(draw).not.toHaveBeenCalled();
    office.update({ ...staff('backend'), people: [person('backend', { hand: true })] });
    screen.tick(5);
    expect(draw).toHaveBeenCalled();
  });

  // a view that only listens
  function listener() {
    const heard = { bursts: [] as string[], news: false };
    const make: MakeView = () => ({
      id: 'third' as ViewId,
      ready: Promise.resolve(),
      spread: 1,
      share: () => {},
      step: () => {},
      destroy: () => {},
      burst: (person) => void heard.bursts.push(person),
      news: () => {
        const fresh = heard.news;
        heard.news = false;
        return fresh;
      },
    });
    return { heard, make };
  }

  async function listening(start: Partial<OfficeStart> = {}) {
    shareBuiltOffice();
    const { heard, make } = listener();
    const screen = invented();
    const made = mounted(start, { display: screen, views: [solidView, make] });
    made.office.update(staff('allrounder', 'backend'));
    await vi.waitFor(() => expect(screen.waiting).toBe(1), { timeout: 20_000 });
    screen.tick(2);
    return { ...made, screen, heard };
  }

  test('a_message_bursts_at_its_receiver_when_it_arrives', async () => {
    const { office, screen, heard } = await listening();
    office.tell({ kind: 'message', from: 'allrounder', to: 'backend' });
    screen.tick(30);
    expect(heard.bursts).toEqual([]);
    screen.tick(150);
    expect(heard.bursts).toEqual(['backend']);
  });

  test('motion_off_draws_points_that_arrive_late', async () => {
    const { office, screen, heard } = await listening({ motion: false });
    await new Promise((done) => setTimeout(done, 300));
    screen.tick(120);
    const draw = vi.spyOn(office.renderer!, 'render');
    screen.tick(30);
    expect(draw).not.toHaveBeenCalled();
    heard.news = true;
    screen.tick(3);
    expect(draw).toHaveBeenCalledTimes(1);
  });

  // the size of the canvas at the last draw, another one since means an empty picture
  function drawnAt(office: OpenOffice) {
    const renderer = office.renderer!;
    const size = () => `${renderer.domElement.width} x ${renderer.domElement.height}`;
    const draw = renderer.render.bind(renderer);
    const last = { size: size(), now: size };
    vi.spyOn(renderer, 'render').mockImplementation((...all) => {
      last.size = size();
      draw(...all);
    });
    return last;
  }

  test('a_quality_step_never_shows_an_empty_picture', async () => {
    const { office, screen } = await standing();
    const drawn = drawnAt(office);
    let time = performance.now();
    vi.spyOn(performance, 'now').mockImplementation(() => time);
    let narrowest = 640;
    for (let i = 0; i < 100; i += 1) {
      time += 40;
      screen.tick(1, 40);
      expect(drawn.now()).toBe(drawn.size);
      narrowest = Math.min(narrowest, office.renderer!.domElement.width);
    }
    // the step gains nothing here and is taken back later
    expect(narrowest).toBeLessThan(640);
  });

  test('a_resize_leaves_no_empty_picture_when_where_is_asked_first', async () => {
    const { office, host } = await standing(staff('backend'), { motion: false });
    const drawn = drawnAt(office);
    host.style.width = '500px';
    office.where(backend);
    expect(drawn.now()).toBe('500 x 360');
    expect(drawn.size).toBe('500 x 360');
  });

  test('a_resize_while_paused_keeps_a_picture', async () => {
    const { office, host } = await standing(staff('backend'));
    office.pause(true);
    const drawn = drawnAt(office);
    host.style.width = '500px';
    await vi.waitFor(() => expect(drawn.now()).toBe('500 x 360'));
    expect(drawn.size).toBe('500 x 360');
  });

  test('a_context_lost_once_comes_back', async () => {
    const { office, screen, events } = await standing();
    const restore = await lose(office);
    screen.tick(120);
    await restore();
    screen.tick(400);
    expect(events.failed).not.toHaveBeenCalled();
  });

  test('no_name_floats_in_a_lost_picture', async () => {
    const { office, screen, host } = await standing();
    const name = host.querySelector('button')!;
    const restore = await lose(office);
    expect(name.checkVisibility({ visibilityProperty: true })).toBe(false);

    await restore();
    // the picture is built anew before the names come back
    await vi.waitFor(
      () => {
        screen.tick(2);
        expect(name.checkVisibility({ visibilityProperty: true })).toBe(true);
      },
      { timeout: 20_000 },
    );
  });

  test('a_context_lost_for_good_says_failed_and_cleans_up', async () => {
    const ended = vi.spyOn(Worker.prototype, 'terminate');
    const { office, screen, events, host } = await standing();
    await lose(office);
    screen.tick(240);
    expect(events.failed).not.toHaveBeenCalled();
    screen.tick(120);
    expect(events.failed).toHaveBeenCalledTimes(1);
    expect(host.children).toHaveLength(0);
    expect(ended).toHaveBeenCalledTimes(1);
    expect(screen.waiting).toBe(0);
    office.destroy();
  });

  test('a_context_lost_twice_says_failed', async () => {
    const { office, screen, events } = await standing();
    const restore = await lose(office);
    await restore();
    await vi.waitFor(
      async () => {
        screen.tick();
        expect(office.where(backend)).not.toBeNull();
      },
      { timeout: 20_000 },
    );
    await lose(office);
    await vi.waitFor(() => expect(events.failed).toHaveBeenCalledTimes(1));
  });

  test('a_context_lost_while_the_points_are_made_says_failed', async () => {
    const send = Worker.prototype.postMessage as (message: unknown) => void;
    let asked = 0;
    let answered = false;
    vi.spyOn(Worker.prototype, 'postMessage').mockImplementation(function (this: Worker, message) {
      // the points asked for after the lost context never come
      if (message.job.type === 'dots' && ++asked > 1) return;
      if (message.job.type === 'dots')
        this.addEventListener('message', ({ data }) => (answered ||= data.id === message.id));
      send.call(this, message);
    });
    const { office, screen, events } = await standing(undefined, {}, 'fresh');
    await vi.waitFor(() => expect(answered).toBe(true), { timeout: 20_000 });
    const restore = await lose(office);
    await restore();
    await vi.waitFor(
      () => {
        screen.tick();
        expect(asked).toBe(2);
      },
      { timeout: 20_000 },
    );
    await lose(office);
    await vi.waitFor(() => expect(events.failed).toHaveBeenCalledTimes(1));
  });

  test('a_broken_worker_says_failed', async () => {
    const posted = vi.spyOn(Worker.prototype, 'postMessage');
    const { events } = await standing(undefined, {}, 'fresh');
    const worker = posted.mock.contexts[0] as Worker;
    worker.onerror!(new ErrorEvent('error', { message: 'broken' }));
    await vi.waitFor(() => expect(events.failed).toHaveBeenCalledTimes(1));
  });

  test('a_failed_start_closes_what_it_opened', async () => {
    const posted = vi.spyOn(Worker.prototype, 'postMessage');
    const ended = vi.spyOn(Worker.prototype, 'terminate');
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const broken: MakeView = () => {
      throw new Error('no view');
    };
    const { host, events, office } = mounted({}, { views: [solidView, broken] });
    const own = host.appendChild(document.createElement('p'));
    await vi.waitFor(() => expect(events.failed).toHaveBeenCalledTimes(1));
    expect([...host.children]).toEqual([own]);
    expect(ended).toHaveBeenCalledTimes(1);
    expect(posted.mock.contexts.length).toBeGreaterThan(0);
    office.destroy();
    await new Promise((done) => setTimeout(done, 200));
  });

  test('without_webgl_it_says_failed', async () => {
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    const messages = vi.spyOn(Worker.prototype, 'postMessage');
    const { office, events, host } = mounted();
    await vi.waitFor(() => expect(events.failed).toHaveBeenCalledTimes(1));
    office.update(staff('backend'));
    office.pause(true);
    expect(office.where(backend)).toBeNull();
    office.destroy();
    expect(host.children).toHaveLength(0);
    expect(messages).not.toHaveBeenCalled();
  });

  test('destroy_leaves_nothing', async () => {
    const signals: AbortSignal[] = [];
    const add = EventTarget.prototype.addEventListener;
    vi.spyOn(window, 'addEventListener').mockImplementation(function (type, run, options) {
      if (typeof options === 'object' && options.signal) signals.push(options.signal);
      add.call(window, type, run, options);
    });
    const ended = vi.spyOn(Worker.prototype, 'terminate');
    const { office, screen, host } = await standing();
    office.destroy();
    office.destroy();
    expect(host.children).toHaveLength(0);
    expect(screen.waiting).toBe(0);
    expect(screen.watching).toBe(0);
    expect(ended).toHaveBeenCalledTimes(1);
    expect(signals.length).toBeGreaterThan(0);
    expect(signals.every((signal) => signal.aborted)).toBe(true);
    const frames = vi.spyOn(window, 'requestAnimationFrame');
    await new Promise((done) => setTimeout(done, 300));
    expect(frames).not.toHaveBeenCalled();
  });
});

// a view with a name of its own that records what it is shown
function plain(id: string, seen: (string | null)[] = []): MakeView {
  return () => ({
    id: id as ViewId,
    ready: Promise.resolve(),
    spread: 1,
    share: () => {},
    step: (frame) => void seen.push(frame.hovered),
    destroy: () => {},
  });
}

describe('wiring', { timeout: 60_000 }, () => {
  async function wired(start: Partial<OfficeStart> = {}, views = [solidView, plain('dots')]) {
    shareBuiltOffice();
    const screen = invented();
    const made = mounted(start, { display: screen, views });
    made.office.update(staff('backend'));
    await vi.waitFor(() => expect(screen.waiting).toBe(1), { timeout: 20_000 });
    screen.tick(2);
    return { ...made, screen, canvas: made.host.querySelector('canvas')! };
  }

  const wheel = (canvas: HTMLCanvasElement) =>
    canvas.dispatchEvent(
      new WheelEvent('wheel', { clientX: 320, clientY: 180, deltaY: -20, cancelable: true }),
    );
  const press = (office: OpenOffice, name: string) =>
    office.keys.find((entry) => entry.key === name)!.run(true);
  const dotted = (host: HTMLElement) => {
    flushSync();
    return host.querySelector('.labels.dots') !== null;
  };

  test.for([
    ['solid', 'overview'],
    ['dots', 'floor'],
  ] as const)('the_first_place_is_told_after_ready_in_%s', async ([view, level]) => {
    const { events } = await wired({ view });
    expect(events.moved.mock.calls).toEqual([[{ level }]]);
    expect(events.ready.mock.invocationCallOrder[0]).toBeLessThan(
      events.moved.mock.invocationCallOrder[0]!,
    );
  });

  test('the_key_v_takes_the_next_view_and_says_it', async () => {
    const { office, events, screen } = await wired({}, [solidView, plain('dots'), plain('third')]);
    for (let i = 0; i < 3; i += 1) {
      press(office, 'v');
      screen.tick(100);
    }
    expect(events.viewed.mock.calls).toEqual([['dots'], ['third'], ['solid']]);
  });

  test('a_view_asked_for_is_not_told_back', async () => {
    const { office, events, screen } = await wired();
    office.view('dots');
    screen.tick(100);
    office.go({ level: 'room', room: 'dev' });
    screen.tick(100);
    expect(events.viewed).not.toHaveBeenCalled();
    expect(events.steered).not.toHaveBeenCalled();
  });

  test('the_hand_on_the_camera_is_told', async () => {
    const { office, events, screen, canvas } = await wired();
    wheel(canvas);
    screen.tick(5);
    wheel(canvas);
    expect(events.steered).toHaveBeenCalledTimes(1);
    office.go({ level: 'overview' });
    press(office, '+');
    expect(events.steered).toHaveBeenCalledTimes(2);
  });

  test('the_view_already_shown_changes_nothing', async () => {
    const { office, events, screen } = await wired();
    office.view('dots');
    office.go({ level: 'overview' });
    screen.tick(100);
    events.moved.mockClear();
    office.view('dots');
    expect(events.moved).not.toHaveBeenCalled();
  });

  test('the_names_change_half_way', async () => {
    const { office, screen, host } = await wired();
    office.view('dots');
    screen.tick(20);
    expect(dotted(host)).toBe(false);
    screen.tick(40);
    expect(dotted(host)).toBe(true);
    screen.tick(60);
    office.view('solid');
    screen.tick(20);
    expect(dotted(host)).toBe(true);
    screen.tick(40);
    expect(dotted(host)).toBe(false);
  });

  test('pause_keeps_the_state_and_rests_the_hand', async () => {
    const { office, events, screen, canvas } = await wired();
    screen.tick(30);
    events.moved.mockClear();
    office.pause(true);
    const posted = vi.spyOn(Worker.prototype, 'postMessage');
    office.update(staff('backend', 'frontend'));
    wheel(canvas);
    press(office, '+');
    press(office, 'w');
    press(office, 'v');
    expect(posted).not.toHaveBeenCalled();
    expect(events.steered).not.toHaveBeenCalled();
    expect(events.moved).not.toHaveBeenCalled();
    expect(events.viewed).not.toHaveBeenCalled();
    office.pause(false);
    await vi.waitFor(
      () => {
        screen.tick();
        expect(office.where({ kind: 'person', id: 'frontend' })).not.toBeNull();
      },
      { timeout: 20_000 },
    );
    wheel(canvas);
    expect(events.steered).toHaveBeenCalledTimes(1);
  });

  test('a_window_that_loses_focus_lets_go_of_the_keys', async () => {
    const steer = vi.spyOn(Sim.prototype, 'steer');
    const { office, screen } = await wired();
    press(office, 'w');
    screen.tick(3);
    expect(steer.mock.lastCall![0]).not.toBeNull();
    window.dispatchEvent(new Event('blur'));
    expect(steer.mock.lastCall![0]).toBeNull();
  });

  test('somebody_near_the_walking_ceo_is_told_once', async () => {
    vi.spyOn(Sim.prototype, 'nearby').mockReturnValue('backend');
    const { office, events, screen } = await wired();
    expect(events.nearby).not.toHaveBeenCalled();
    office.go({ level: 'walk' });
    screen.tick(10);
    office.go({ level: 'overview' });
    screen.tick(10);
    expect(events.nearby.mock.calls).toEqual([['backend'], [null]]);
  });

  test('a_result_is_felt', async () => {
    const feel = vi.spyOn(Sim.prototype, 'feel');
    const { office } = await wired();
    office.tell({ kind: 'result', person: 'backend', good: false });
    expect(feel.mock.calls).toEqual([['backend', false]]);
  });

  test.for([true, false])('the_streams_start_as_asked_%s', async (streams) => {
    const set = vi.spyOn(OfficeScene.prototype, 'streams');
    await wired({ streams });
    expect(set.mock.calls).toEqual([[streams]]);
  });

  test('the_view_hears_who_is_pointed_at', async () => {
    const seen: (string | null)[] = [];
    const { office, screen, canvas } = await wired({}, [solidView, plain('dots', seen)]);
    const at = middle(office.where(backend)!);
    canvas.dispatchEvent(
      new PointerEvent('pointermove', { pointerType: 'mouse', clientX: at.x, clientY: at.y }),
    );
    screen.tick();
    expect(seen.at(-1)).toBe('backend');
  });

  test('a_click_on_a_room_title_says_where', async () => {
    const { events, screen, host } = await wired();
    let title: HTMLElement | null = null;
    await vi.waitFor(() => {
      screen.tick();
      title = host.querySelector<HTMLElement>('button.room.shown');
      expect(title).not.toBeNull();
    });
    events.moved.mockClear();
    title!.click();
    expect(events.moved.mock.calls).toEqual([[expect.objectContaining({ level: 'room' })]]);
  });

  test('a_context_back_is_drawn_with_motion_off', async () => {
    const { office, screen } = await wired({ motion: false });
    screen.tick(60);
    const restore = await lose(office);
    screen.tick(10);
    await restore();
    const draw = vi.spyOn(OfficeScene.prototype, 'draw');
    await vi.waitFor(
      () => {
        screen.tick();
        expect(draw).toHaveBeenCalled();
      },
      { timeout: 20_000 },
    );
  });
});

function mouse(type: 'mousePressed' | 'mouseMoved' | 'mouseReleased', x: number, y: number) {
  // the mouse of the browser counts from the page around the frame of the test
  const frame = window.frameElement!.getBoundingClientRect();
  const scale = frame.width / window.innerWidth;
  return cdp().send('Input.dispatchMouseEvent', {
    type,
    x: frame.left + x * scale,
    y: frame.top + y * scale,
    button: 'left',
    buttons: type === 'mouseReleased' ? 0 : 1,
    clickCount: 1,
  });
}

describe('names', { timeout: 60_000 }, () => {
  async function named() {
    const made = await standing(staff('backend'));
    made.office.go({ level: 'room', room: 'dev' });
    made.screen.tick(150);
    const name = () =>
      [...made.host.querySelectorAll<HTMLElement>('button.who.shown')].find((button) =>
        button.textContent!.includes('backend'),
      )!;
    await vi.waitFor(() => {
      made.screen.tick();
      expect(name()).toBeDefined();
    });
    const box = name().getBoundingClientRect();
    const pressed: EventTarget[] = [];
    name().addEventListener('pointerdown', (event) => pressed.push(event.target!));
    const at = middle(box as DOMRect);
    return { ...made, at, pressed };
  }

  test('a_drag_that_starts_on_a_name_moves_the_camera', async () => {
    const { office, screen, events, at, pressed } = await named();
    const before = office.where(desk)!;
    await mouse('mousePressed', at.x, at.y);
    for (let step = 1; step <= 8; step += 1) {
      await mouse('mouseMoved', at.x + step * 10, at.y);
      screen.tick();
    }
    await mouse('mouseReleased', at.x + 80, at.y);
    screen.tick(60);
    expect(office.where(desk)!.x - before.x).toBeGreaterThan(40);
    expect(events.picked).not.toHaveBeenCalled();
    expect(pressed).toHaveLength(1);
  });

  test('a_click_on_a_name_stays_on_the_name', async () => {
    const { events, at, pressed } = await named();
    await mouse('mousePressed', at.x, at.y);
    await mouse('mouseMoved', at.x + 2, at.y);
    await mouse('mouseReleased', at.x + 2, at.y);
    await vi.waitFor(() =>
      expect(events.picked).toHaveBeenCalledWith({ kind: 'person', id: 'backend' }),
    );
    expect(events.picked).toHaveBeenCalledTimes(1);
    expect(pressed).toHaveLength(1);
  });

  test('the_wheel_on_a_name_zooms', async () => {
    const { office, screen, at } = await named();
    const before = office.where(desk)!;
    document.elementFromPoint(at.x, at.y)!.dispatchEvent(
      new WheelEvent('wheel', {
        clientX: at.x,
        clientY: at.y,
        deltaY: -200,
        bubbles: true,
        cancelable: true,
      }),
    );
    screen.tick(90);
    expect(office.where(desk)!.width).toBeGreaterThan(before.width * 1.1);
  });
});
