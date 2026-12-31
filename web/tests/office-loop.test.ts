import { expect, test } from 'vitest';
import { Loop, type Display, type Steps } from '../src/office/loop';

// a screen with an invented clock
class Screen implements Display {
  time = 0;
  isHidden = false;
  spent = 0; // by the script in the frame
  private next = 0;
  private readonly frames = new Map<number, (time: number) => void>();
  private readonly watchers = new Set<() => void>();

  constructor(public rate = 60) {}

  get waiting(): number {
    return this.frames.size;
  }
  get watching(): number {
    return this.watchers.size;
  }
  request(frame: (time: number) => void): number {
    this.frames.set(++this.next, frame);
    return this.next;
  }
  cancel(handle: number): void {
    this.frames.delete(handle);
  }
  hidden(): boolean {
    return this.isHidden;
  }
  now(): number {
    return this.time + this.spent;
  }
  watch(changed: () => void): () => void {
    this.watchers.add(changed);
    return () => this.watchers.delete(changed);
  }
  show(visible: boolean): void {
    this.isHidden = !visible;
    for (const changed of this.watchers) changed();
  }
  tick(after = 1000 / this.rate): void {
    this.time += after;
    const due = [...this.frames];
    this.frames.clear();
    for (const [, frame] of due) frame(this.time);
  }
  run(seconds: number): void {
    for (let i = 0; i < Math.round(seconds * this.rate); i += 1) this.tick();
  }
}

function office(rate = 60) {
  const screen = new Screen(rate);
  const calls: string[] = [];
  const passed: number[] = [];
  const costs: number[][] = [];
  const state = { changed: false, during: (_step: string) => {} };
  const call = (step: string) => {
    calls.push(step);
    state.during(step);
  };
  const steps: Steps = {
    settle: () => call('settle'),
    simulate: (seconds) => {
      passed.push(seconds);
      call('simulate');
    },
    camera: () => call('camera'),
    changed: () => state.changed,
    views: () => call('views'),
    effects: () => call('effects'),
    draw: () => call('draw'),
    labels: () => call('labels'),
    drawn: (script, interval) => void costs.push([script, interval]),
  };
  const loop = new Loop(steps, screen);
  const drawn = () => calls.filter((step) => step === 'draw').length;
  const clear = () => void ((calls.length = 0), (passed.length = 0));
  return { screen, loop, calls, passed, costs, state, drawn, clear };
}

const picture = ['settle', 'camera', 'views', 'effects', 'draw', 'labels'];
const frame = ['simulate', 'camera', 'views', 'effects', 'draw', 'labels'];

test('steps_run_in_order', () => {
  const { screen, calls, passed } = office();
  screen.tick();
  expect(calls).toEqual(picture);
  calls.length = 0;
  screen.tick();
  expect(calls).toEqual(frame);
  expect(passed[0]).toBeCloseTo(1 / 60);
  expect(screen.waiting).toBe(1);
});

test.for([
  [60, 60],
  [75, 75],
  [119.88, 60],
  [120, 60],
  [144, 72],
  [165, 82],
  [240, 60],
])('fast_screen_keeps_sixty %s', ([rate, expected]) => {
  const { screen, passed, drawn, clear } = office(rate);
  screen.run(2);
  clear();
  screen.run(4);
  expect(drawn() / 4).toBeGreaterThan(expected! - 1);
  expect(drawn() / 4).toBeLessThan(expected! + 1);
  const whole = passed.reduce((sum, seconds) => sum + seconds, 0);
  expect(whole).toBeCloseTo(4, 1);
});

test('the_rate_follows_the_window_to_another_screen', () => {
  const { screen, drawn, clear } = office(165);
  screen.run(2);
  screen.rate = 60;
  screen.run(2);
  clear();
  screen.run(1);
  expect(drawn()).toBe(60);
  screen.rate = 165;
  screen.run(2);
  clear();
  screen.run(2);
  expect(drawn()).toBe(165);
});

test('a_busy_screen_is_not_taken_for_a_slow_one', () => {
  const { screen, state, drawn, clear } = office(165);
  screen.run(1);
  // from here on every drawn frame misses one refresh
  let late = false;
  state.during = (step) => void (late ||= step === 'draw');
  const run = (ticks: number) => {
    for (let i = 0; i < ticks; i += 1) {
      const after = (late ? 2000 : 1000) / 165;
      late = false;
      screen.tick(after);
    }
  };
  run(200);
  clear();
  run(100);
  expect(drawn()).toBe(50);
});

test('hidden_page_draws_nothing', () => {
  const { screen, calls } = office();
  screen.run(1);
  screen.show(false);
  calls.length = 0;
  expect(screen.waiting).toBe(0);
  screen.run(2);
  expect(calls).toEqual([]);
});

test('coming_back_shows_the_present', () => {
  const { screen, calls, passed } = office();
  screen.run(1);
  screen.show(false);
  screen.time += 60_000;
  calls.length = 0;
  passed.length = 0;
  screen.show(true);
  expect(screen.waiting).toBe(1);
  screen.tick();
  expect(calls).toEqual(picture);
  screen.tick();
  expect(passed).toEqual([expect.closeTo(1 / 60)]);
});

test('a_long_gap_shows_the_present', () => {
  const { screen, calls } = office();
  screen.run(1);
  calls.length = 0;
  screen.tick(3000);
  expect(calls).toEqual(picture);
});

test('a_short_hitch_is_a_small_step', () => {
  const { screen, calls, passed } = office();
  screen.run(1);
  calls.length = 0;
  passed.length = 0;
  screen.tick(120);
  expect(calls).toEqual(frame);
  expect(passed).toEqual([0.05]);
});

test('pause_rests_until_both_reasons_are_gone', () => {
  const { screen, loop, calls } = office();
  screen.run(1);
  loop.pause(true);
  loop.pause(true);
  expect(screen.waiting).toBe(0);
  screen.show(false);
  screen.show(true);
  expect(screen.waiting).toBe(0);
  screen.show(false);
  loop.pause(false);
  expect(screen.waiting).toBe(0);
  calls.length = 0;
  screen.show(true);
  loop.pause(false);
  expect(screen.waiting).toBe(1);
  screen.tick();
  expect(calls).toEqual(picture);
});

test('a_loop_made_on_a_hidden_page_waits', () => {
  const screen = new Screen();
  screen.isHidden = true;
  const nothing = () => {};
  new Loop(
    {
      settle: nothing,
      simulate: nothing,
      camera: nothing,
      changed: () => false,
      views: nothing,
      effects: nothing,
      draw: nothing,
      labels: nothing,
      drawn: nothing,
    },
    screen,
  );
  expect(screen.waiting).toBe(0);
});

test('motion_off_draws_only_on_change', () => {
  const { screen, loop, calls, state, drawn, clear } = office();
  screen.run(1);
  clear();
  loop.motion(false);
  screen.tick();
  expect(drawn()).toBe(1);
  clear();
  screen.run(1);
  expect(drawn()).toBe(0);
  expect(new Set(calls)).toEqual(new Set(['simulate', 'camera']));

  state.changed = true;
  clear();
  screen.tick();
  expect(calls).toEqual(frame);
  state.changed = false;

  clear();
  loop.redraw();
  screen.run(1);
  expect(drawn()).toBe(1);

  clear();
  screen.show(false);
  screen.show(true);
  screen.run(1);
  expect(drawn()).toBe(1);

  loop.motion(true);
  clear();
  screen.run(1);
  expect(drawn()).toBe(60);
});

test('destroy_in_a_step_ends_at_once', () => {
  const { screen, loop, calls, state } = office();
  screen.tick();
  calls.length = 0;
  state.during = (step) => void (step === 'camera' && loop.destroy());
  screen.tick();
  expect(calls).toEqual(['simulate', 'camera']);
  expect(screen.waiting).toBe(0);
  expect(screen.watching).toBe(0);
  loop.destroy();
  loop.pause(false);
  loop.redraw();
  expect(screen.waiting).toBe(0);
});

test('pause_in_a_step_ends_the_frame', () => {
  const { screen, loop, calls, state } = office();
  screen.tick();
  calls.length = 0;
  state.during = (step) => void (step === 'simulate' && loop.pause(true));
  screen.tick();
  expect(calls).toEqual(['simulate']);
  expect(screen.waiting).toBe(0);
});

test('a_step_that_throws_is_loud_and_the_loop_goes_on', () => {
  const { screen, calls, state } = office();
  state.during = (step) => {
    if (step === 'settle') throw new Error('broken');
  };
  expect(() => screen.tick()).toThrow('broken');
  state.during = () => {};
  calls.length = 0;
  screen.tick();
  expect(calls).toEqual(picture);

  state.during = (step) => {
    if (step === 'draw') throw new Error('broken');
  };
  expect(() => screen.tick()).toThrow('broken');
  expect(screen.waiting).toBe(1);
});

test('every_picture_drawn_says_what_it_cost', () => {
  const { screen, loop, state, costs } = office();
  state.during = (step) => void (step === 'draw' && (screen.spent += 4));
  screen.tick();
  expect(costs).toEqual([]);
  screen.tick();
  expect(costs).toEqual([[4, expect.closeTo(1000 / 60)]]);
  loop.motion(false);
  screen.tick();
  costs.length = 0;
  screen.tick();
  expect(costs).toEqual([]);
});
