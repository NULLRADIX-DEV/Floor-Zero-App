import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { cdp, page } from 'vitest/browser';
import '../src/look/base.css';
import { fly, type Flight } from '../src/motion/flights.svelte.js';
import Flights from '../src/motion/Flights.svelte';
import { shift } from '../src/motion/shift';
import { flow } from '../src/motion/stream';
import { setMotion, timing } from '../src/motion/timing';
import { calm, frames, jumps, resting, see, watch, type Seen } from './support/frames';
import { steppedClock, until } from './support/steppedClock';
import Block from './support/Block.svelte';
import Blocks from './support/Blocks.svelte';
import Panel from './support/Panel.svelte';
import Rows from './support/Rows.svelte';

const nearest = { place: 2, opacity: 0.02 };
const here = new DOMRect(100, 700, 300, 40);
const there = new DOMRect(1000, 100, 300, 40);
const card = { from: here, to: there, look: 'card', text: 'Summe einer Spalte' } as const;

const find = (selector: string) => document.querySelector<HTMLElement>(selector);
const row = (name: string) => find(`li[data-name="${name}"]`)!;
const litPixels = (canvas: HTMLCanvasElement) => {
  const { data } = canvas.getContext('2d')!.getImageData(0, 0, canvas.width, canvas.height);
  return [...data.keys()]
    .filter((index) => index % 4 === 3 && data[index]! > 0)
    .map((index) => ((index - 3) / 4) % canvas.width);
};
const blocks = () => [...document.querySelectorAll('.block')];
const copies = () => [...document.querySelectorAll('.copy')];

function expectSamePlace(now: Seen, before: Seen): void {
  expect(Math.hypot(now.x - before.x, now.y - before.y)).toBeLessThanOrEqual(nearest.place);
  expect(Math.abs(now.width - before.width)).toBeLessThanOrEqual(nearest.place);
  expect(Math.abs(now.opacity - before.opacity)).toBeLessThanOrEqual(nearest.opacity);
}

function expectNoJump(largest: ReturnType<typeof jumps>): void {
  expect(largest.place).toBeLessThanOrEqual(nearest.place);
  expect(largest.opacity).toBeLessThanOrEqual(nearest.opacity);
}

const flightJumps = (seen: Seen[], way = 1100) =>
  jumps(seen, way, timing().slow, (part) => part * 20);

// The fade tells how far the last frame seen was
function expectLanding(seen: Seen[], goal: DOMRect): void {
  const last = seen.at(-1)!;
  const copyHeight = 37.5;
  const limit = 1 + 1100 * (1 - timing().ease(1 - last.opacity / 3));
  expect(last.opacity).toBeLessThan(0.5);
  expect(Math.abs(last.x - goal.x)).toBeLessThanOrEqual(limit);
  expect(Math.abs(last.y - (goal.y + (goal.height - copyHeight) / 2))).toBeLessThanOrEqual(limit);
}

function place(style: string): HTMLElement {
  const element = document.createElement('div');
  element.dataset.temporary = '';
  element.style.cssText = `position: fixed; ${style}`;
  document.body.append(element);
  return element;
}

async function launch(flight: Partial<Flight>) {
  const started = Number(document.timeline.currentTime);
  fly({ key: 'order', ...card, ...flight });
  await Promise.resolve();
  const copy = copies()[0]!;
  return { copy, seen: [see(copy)], started };
}

const fadedBelow = (element: Element, opacity: number) => () => see(element).opacity < opacity;

let clock: ReturnType<typeof steppedClock>;

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(true);
  await calm();
  clock = steppedClock();
});

afterEach(async () => {
  setMotion(false);
  await frames(3);
  clock.stop();
  document.querySelectorAll('[data-temporary]').forEach((element) => element.remove());
});

test('script_and_styles_share_one_timing', () => {
  const probe = document.createElement('div');
  document.body.append(probe);
  const { quick, move, slow, guard, ease } = timing();

  for (const [name, time] of Object.entries({
    '--move-quick': quick,
    '--move': move,
    '--move-slow': slow,
    '--guard': guard,
  })) {
    probe.style.transition = `opacity var(${name}) var(--ease)`;
    expect(parseFloat(getComputedStyle(probe).transitionDuration) * 1000).toBeCloseTo(time);
  }

  const easing = getComputedStyle(probe).transitionTimingFunction;
  probe.style.transition = 'none';
  const motion = probe.animate({ opacity: [0, 1] }, { duration: 1000, easing });
  motion.pause();
  for (const part of [0.02, 0.1, 0.25, 0.5, 0.9]) {
    motion.currentTime = part * 1000;
    expect(ease(part)).toBeCloseTo(Number(getComputedStyle(probe).opacity), 3);
  }
  probe.remove();
});

test('turned_around_leaving_continues_from_its_opacity', async () => {
  const { rerender } = await render(Panel, { open: true });
  await until(() => resting(find('.panel')!));
  const panel = find('.panel')!;
  const seen = [see(panel)];

  await rerender({ open: false });
  await watch(panel, seen, fadedBelow(panel, 0.6));
  const before = see(panel);
  await rerender({ open: true });
  expectSamePlace(see(panel), before);
  await watch(panel, seen);

  expect(find('.panel')).toBe(panel);
  expect(Math.min(...seen.map(({ opacity }) => opacity))).toBeGreaterThan(0);
  expect(seen.at(-1)!.opacity).toBe(1);
  expectNoJump(jumps(seen, 8, timing().quick));
});

test('interrupted_shift_starts_where_it_is', async () => {
  const { rerender } = await render(Rows, { names: ['Helena', 'Kai', 'Mira', 'Timo'] });
  await until(() => resting(row('Helena')));
  const helena = row('Helena');
  const home = see(helena);
  const seen = [home];

  await rerender({ names: ['Kai', 'Mira', 'Timo', 'Helena'] });
  await watch(helena, seen, () => see(helena).y - home.y > 60);
  const before = see(helena);
  await rerender({ names: ['Helena', 'Kai', 'Mira', 'Timo'] });
  expectSamePlace(see(helena), before);
  await watch(helena, seen);

  expect(before.y - home.y).toBeLessThan(180);
  expect(seen.at(-1)!.y).toBe(home.y);
  expectNoJump(jumps(seen, 180));
});

test('shift_starts_at_the_old_place_in_both_directions', () => {
  const { css } = shift(document.body, { from: here, to: there });

  expect(css!(0, 1)).toBe('transform: translate(-900px, 600px); filter: opacity(1)');
  expect(css!(1, 0)).toBe('transform: translate(0px, 0px); filter: opacity(1)');
});

test('a_row_that_passes_others_is_gone_while_it_crosses_their_text', () => {
  const near = new DOMRect(here.x, here.y - here.height, here.width, here.height);
  const passing = shift(document.createElement('p'), { from: here, to: there }).css!;
  const closingUp = shift(document.createElement('p'), { from: here, to: near }).css!;

  for (const left of [0.75, 0.5, 0.2]) expect(passing(1 - left, left)).toContain('opacity(0)');
  expect(closingUp(0.5, 0.5)).toContain('opacity(1)');
});

test('a_glide_cut_off_goes_on_as_clear_as_it_was', () => {
  const node = document.createElement('p');
  const clock = vi.spyOn(performance, 'now').mockReturnValue(0);
  shift(node, { from: here, to: there });
  let half = 0;
  while (timing().ease(half) < 0.5) half += 0.01;
  clock.mockReturnValue(timing().move * half);
  const back = shift(node, { from: there, to: here }).css!;
  clock.mockRestore();

  // half way it was out of sight
  expect(back(0, 1)).toContain('filter: opacity(0)');
  expect(back(1, 0)).toContain('filter: opacity(1)');
});

test('row_shifts_while_it_still_appears_without_a_jump', async () => {
  const { rerender } = await render(Rows, { names: ['Kai', 'Mira'] });
  await until(() => resting(row('Kai')));
  await rerender({ names: ['Helena', 'Kai', 'Mira'] });
  await frames(3);
  const helena = row('Helena');
  const seen = [see(helena)];

  await rerender({ names: ['Kai', 'Mira', 'Helena'] });
  expectSamePlace(see(helena), seen[0]!);
  await watch(helena, seen);

  expect(seen.at(-1)!.opacity).toBe(1);
  expectNoJump(jumps(seen, 128));
});

test('row_leaves_while_it_moves_and_the_others_do_not_jump', async () => {
  const { rerender } = await render(Rows, { names: ['Helena', 'Kai', 'Mira', 'Timo'] });
  await until(() => resting(row('Helena')));
  const timo = row('Timo');
  const seen = [see(timo)];

  await rerender({ names: ['Kai', 'Helena', 'Mira', 'Timo'] });
  await watch(timo, seen, () => see(row('Kai')).y < 40);
  await rerender({ names: ['Kai', 'Mira', 'Timo'] });
  await watch(timo, seen, () => !row('Helena') && timo.getAnimations().length === 0);

  expect(find('li[data-name="Helena"]')).toBeNull();
  expect(seen[0]!.y - seen.at(-1)!.y).toBe(60);
  expectNoJump(jumps(seen, 60));
});

test('row_comes_back_while_it_leaves_without_a_jump', async () => {
  const { rerender } = await render(Rows, { names: ['Helena', 'Kai', 'Mira', 'Timo'] });
  await until(() => resting(row('Helena')));
  const helena = row('Helena');
  const timo = row('Timo');
  const seen = [see(helena)];
  const below = [see(timo)];
  const both = (done: () => boolean) =>
    Promise.all([watch(helena, seen, done), watch(timo, below, done)]);

  await rerender({ names: ['Kai', 'Helena', 'Mira', 'Timo'] });
  await both(() => see(helena).y - seen[0]!.y > 20);
  await rerender({ names: ['Kai', 'Mira', 'Timo'] });
  await both(fadedBelow(helena, 0.7));
  await rerender({ names: ['Kai', 'Helena', 'Mira', 'Timo'] });
  await both(() => [helena, timo].every((item) => item.getAnimations().length === 0));

  expect(row('Helena')).toBe(helena);
  expect(seen.at(-1)).toMatchObject({ y: seen[0]!.y + 60, opacity: 1 });
  expect(below.at(-1)!.y).toBe(below[0]!.y);
  expect(helena.style).toHaveLength(0);
  expectNoJump(jumps(seen, 60, timing().quick));
  expectNoJump(jumps(below, 60));
});

test('second_flight_with_the_same_key_starts_where_the_first_is', async () => {
  await render(Flights);
  fly({ key: 'order', ...card });
  await until(() => copies().length === 1);
  const copy = copies()[0]!;
  const seen: Seen[] = [];
  await watch(copy, seen, () => see(copy).x > 400);

  const before = see(copy);
  fly({ key: 'order', ...card, to: new DOMRect(100, 100, 300, 40) });
  await Promise.resolve();
  expectSamePlace(see(copy), before);
  expect(copies()).toEqual([copy]);
  await watch(copy, seen);

  expect(before.x).toBeGreaterThan(here.x);
  expect(before.x).toBeLessThan(there.x);
  expect(seen.at(-1)!.x).toBeCloseTo(100, 0);
  expect(seen.at(-1)!.y).toBeCloseTo(100, -1);
  expectNoJump(flightJumps(seen));
  await until(() => copies().length === 0);
});

test('flight_without_a_goal_fades_out', async () => {
  await render(Flights);
  fly({ key: 'order', ...card });
  await until(() => copies().length === 1);
  const copy = copies()[0]!;
  const seen: Seen[] = [];
  await watch(copy, seen, () => see(copy).x > 400);

  const before = see(copy);
  fly({ key: 'order', ...card, to: () => null });
  await Promise.resolve();
  const fading = [see(copy)];
  expectSamePlace(fading[0]!, before);
  await watch(copy, fading);

  for (const now of fading) expect(Math.hypot(now.x - before.x, now.y - before.y)).toBeLessThan(1);
  expect(fading.at(-1)!.opacity).toBeLessThan(0.05);
  expect(copies()).toEqual([]);
});

test('goal_is_measured_again_when_the_window_changes', async () => {
  await render(Flights);
  let goal = there;
  const { copy, seen, started } = await launch({ to: () => goal });
  await watch(copy, seen, () => see(copy).x > 400);

  goal = new DOMRect(600, 100, 300, 40);
  await clock.standingStill(() => page.viewport(1000, 900));
  await watch(copy, seen);

  expectLanding(seen, goal);
  expectNoJump(flightJumps(seen));
  expect(seen.at(-1)!.time - started).toBeLessThan(timing().slow + 50);
});

test('a_centred_flight_lands_in_the_middle_of_a_wide_goal', async () => {
  await render(Flights);
  const goal = new DOMRect(700, 100, 600, 60);
  const { copy } = await launch({ to: goal, centred: true });
  let middle = 0;
  await watch(copy, [], () => {
    const box = copy.getBoundingClientRect();
    if (box.width > 0) middle = box.x + box.width / 2;
    return false;
  });

  expect(Math.abs(middle - (goal.x + goal.width / 2))).toBeLessThan(2);
});

test('flight_lands_on_a_goal_that_slides_in', async () => {
  await render(Flights);
  const dock = place('top: 100px; right: 0; width: 300px; height: 40px; translate: 372px');
  const { copy, seen } = await launch({ to: () => dock.getBoundingClientRect() });
  dock.style.cssText += '; translate: 0; transition: translate var(--move) var(--ease)';
  await watch(copy, seen);

  expectLanding(seen, dock.getBoundingClientRect());
  expectNoJump(flightJumps(seen, 1540));
  expect(dock.getBoundingClientRect().right).toBe(1440);
});

test('flight_turned_while_its_goal_moves_starts_where_it_is', async () => {
  await render(Flights);
  let goal = there;
  const { copy, seen } = await launch({ to: () => goal });
  await watch(copy, seen, () => see(copy).x > 400);
  goal = new DOMRect(900, 500, 300, 40);
  await watch(copy, seen, () => see(copy).x > 700);

  const before = see(copy);
  fly({ key: 'order', ...card, to: here });
  await Promise.resolve();
  expectSamePlace(see(copy), before);
  await watch(copy, seen);
  expectLanding(seen, here);
  expectNoJump(flightJumps(seen));
});

test('flight_lands_after_the_chat_was_scrolled', async () => {
  await render(Flights);
  const chat = place('top: 100px; right: 0; width: 300px; height: 600px; overflow: auto');
  chat.innerHTML =
    '<p style="height: 400px"></p><p style="height: 40px"></p><p style="height: 900px"></p>';
  const entry = chat.children[1]!;
  const { copy, seen } = await launch({ to: () => entry.getBoundingClientRect() });
  await watch(copy, seen, () => see(copy).x > 800);

  chat.scrollTop = 200;
  await watch(copy, seen);

  expectLanding(seen, entry.getBoundingClientRect());
  expectNoJump(flightJumps(seen));
});

test('late_change_does_not_bring_a_faded_copy_back', async () => {
  await render(Flights);
  let goal = there;
  const { copy, seen, started } = await launch({ to: () => goal });
  await watch(copy, seen, () => see(copy).opacity < 0.5 && see(copy).x > 900);

  const late: Seen[] = [see(copy)];
  goal = new DOMRect(980, 100, 300, 40);
  window.dispatchEvent(new Event('resize'));
  await watch(copy, late);

  expect(Math.max(...late.map(({ opacity }) => opacity))).toBe(late[0]!.opacity);
  expect(late.at(-1)!.time - started).toBeLessThan(timing().slow + 50);
});

test('goal_that_vanishes_on_the_way_lets_the_copy_fade', async () => {
  await render(Flights);
  let goal: DOMRect | null = there;
  const { copy, seen } = await launch({ to: () => goal });
  await watch(copy, seen, () => see(copy).x > 400);

  goal = null;
  const fading = [see(copy)];
  await watch(copy, fading);

  expect(fading.at(-1)!.x - fading[0]!.x).toBeLessThan(100);
  expect(fading.at(-1)!.opacity).toBeLessThan(0.05);
  expect(fading.at(-1)!.time - fading[0]!.time).toBeLessThan(timing().move + 50);
});

test('goal_that_is_removed_lets_the_copy_fade', async () => {
  await render(Flights);
  const goal = place('top: 100px; left: 1000px; width: 300px; height: 40px');
  const { copy, seen } = await launch({ to: () => goal.getBoundingClientRect() });
  await watch(copy, seen, () => see(copy).x > 400);

  goal.remove();
  const fading = [see(copy)];
  await watch(copy, fading);
  expectNoJump(flightJumps([...seen, ...fading]));
  expect(fading.at(-1)!.x - fading[0]!.x).toBeLessThan(100);
  expect(fading.at(-1)!.x).toBeGreaterThan(400);
});

test('copy_leaves_visibly_and_shrinks_into_a_small_goal', async () => {
  await render(Flights);
  const button = new DOMRect(1000, 100, 60, 24);
  const text = 'Summe einer CSV-Spalte ausgeben und danach alle Texte kürzen, bis sie passen';
  const { copy, seen } = await launch({ to: button, text });
  await watch(copy, seen);

  expect(seen[0]!.opacity).toBe(1);
  expect(Math.max(...seen.map(({ width }) => width))).toBeLessThanOrEqual(280);
  expect(seen.at(-1)!.width).toBeLessThanOrEqual(61);
  expect(seen.at(-1)!.opacity).toBeLessThan(0.5);
});

test('same_key_keeps_the_text_and_size_of_the_copy', async () => {
  await render(Flights);
  const { copy, seen } = await launch({});
  await watch(copy, seen, () => see(copy).x > 400);
  const { width } = copy.getBoundingClientRect();

  fly({ key: 'order', ...card, look: 'bubble', text: 'Ein ganz anderer und viel längerer Satz' });
  await frames(2);
  expect(copy.textContent).toBe(card.text);
  expect(copy.getBoundingClientRect().width).toBeCloseTo(width, 0);
});

test('flying_copy_takes_no_clicks', async () => {
  const button = document.createElement('button');
  button.style.cssText = 'position: fixed; inset: 0; width: 100%; height: 100%';
  document.body.append(button);
  await render(Flights);
  fly({ key: 'order', ...card });
  await until(() => copies().length === 1);
  await frames(6);

  const { left, top, width, height } = copies()[0]!.getBoundingClientRect();
  expect(document.elementFromPoint(left + width / 2, top + height / 2)).toBe(button);
  expect(copies()[0]!.closest('[aria-hidden="true"]')).not.toBeNull();
  button.remove();
});

test('seventh_flight_arrives_at_once', async () => {
  await render(Flights);
  for (let index = 1; index <= 7; index += 1) fly({ key: `${index}`, ...card, text: `${index}` });
  await until(() => copies().length === 6);
  await frames(3);

  expect(copies().map((copy) => copy.textContent)).toEqual(['1', '2', '3', '4', '5', '6']);
  fly({ key: '6', ...card, to: here });
  await watch(copies()[5]!, [], () => see(copies()[5]!).x < see(copies()[0]!).x - 50);
});

test('dots_flow_on_one_canvas_that_leaves_again', async () => {
  const started = Number(document.timeline.currentTime);
  flow({ from: here, to: there });
  await until(() => Number(document.timeline.currentTime) - started > 450);

  const canvas = find('canvas') as HTMLCanvasElement;
  const { pointerEvents, zIndex } = getComputedStyle(canvas);
  expect(pointerEvents).toBe('none');
  expect(zIndex).toBe(getComputedStyle(document.body).getPropertyValue('--layer-strip'));
  expect(canvas.ariaHidden).toBe('true');

  const lit = litPixels(canvas);
  expect(lit.length).toBeGreaterThan(80);
  expect(Math.max(...lit) - Math.min(...lit)).toBeGreaterThan(200);
  await until(() => !find('canvas'), 180);
});

test('fifth_stream_is_left_out', async () => {
  const right = [new DOMRect(1000, 100, 10, 10), new DOMRect(1000, 800, 10, 10)] as const;
  const left = [new DOMRect(200, 100, 10, 10), new DOMRect(200, 800, 10, 10)] as const;
  for (let index = 0; index < 4; index += 1) flow({ from: right[0], to: right[1] });
  flow({ from: left[0], to: left[1] });
  await frames(12);

  expect(document.querySelectorAll('canvas')).toHaveLength(1);
  const lit = litPixels(find('canvas') as HTMLCanvasElement);
  expect(lit.length).toBeGreaterThan(0);
  expect(Math.min(...lit)).toBeGreaterThan(700);
});

test.for(['row', 'column'] as const)(
  'content_after_a_leaving_block_follows_at_once %s',
  async (direction) => {
    const { rerender } = await render(Block, { open: true, direction });
    await until(() => resting(find('.block')!));
    const block = find('.block')!;
    const [blockBefore, afterBefore] = [see(block), see(find('.after')!)];

    await rerender({ open: false });
    const moved = see(find('.after')!);
    expect(Math.hypot(moved.x - afterBefore.x, moved.y - afterBefore.y)).toBe(100);
    expect(find('.block')).toBe(block);

    const seen = [blockBefore];
    await watch(block, seen);
    expectNoJump(jumps(seen, 8, timing().quick));
    expect(see(find('.after')!)).toMatchObject({ x: moved.x, y: moved.y });

    await rerender({ open: true });
    await frames(1);
    expect(see(find('.block')!).y - blockBefore.y).toBeGreaterThan(2);
    await until(
      () => see(find('.block')!).y === blockBefore.y && see(find('.block')!).opacity === 1,
    );
  },
);

async function expectToStay(leaving: Element[], leave: () => Promise<void>): Promise<void> {
  const before = leaving.map(see);
  const started = before[0]!.time;
  await leave();
  leaving.forEach((element, index) => expectSamePlace(see(element), before[index]!));

  const seen = before.map((now) => [now]);
  await Promise.all(leaving.map((element, index) => watch(element, seen[index]!)));
  for (const way of seen) {
    expectNoJump(jumps(way, 8, timing().quick));
    expect(way.at(-1)!.time - started).toBeLessThan(timing().quick + 50);
  }
}

test('blocks_that_close_together_stay_in_place', async () => {
  const { rerender } = await render(Blocks, { open: true, names: [] });
  await until(() => blocks().every(resting));

  await expectToStay(blocks(), () => rerender({ open: false }));
  expect(blocks()).toEqual([]);
});

test('blocks_that_close_while_they_appear_stay_in_place', async () => {
  const { rerender } = await render(Blocks, { open: false, names: [] });
  await rerender({ open: true });
  await watch(blocks()[0]!, [], () => see(blocks()[0]!).opacity > 0.5);

  await expectToStay(blocks(), () => rerender({ open: false }));
});

test('rows_that_leave_a_list_without_shift_stay_in_place', async () => {
  const { rerender } = await render(Blocks, { open: false, names: ['Helena', 'Kai', 'Mira'] });
  await until(() => blocks().every(resting));

  await expectToStay(blocks(), () => rerender({ names: [] }));
});

test('moving_rows_that_leave_together_stay_on_their_way', async () => {
  const { rerender } = await render(Rows, { names: ['Helena', 'Kai', 'Mira', 'Timo'] });
  await until(() => resting(row('Helena')));
  const leaving = [row('Helena'), row('Kai')];

  await rerender({ names: ['Mira', 'Timo', 'Helena', 'Kai'] });
  await watch(leaving[0]!, [], () => see(leaving[0]!).y > 60);
  const before = leaving.map(see);
  await rerender({ names: ['Mira', 'Timo'] });
  leaving.forEach((element, index) => expectSamePlace(see(element), before[index]!));
});

test('block_that_comes_back_after_motion_off_is_there_at_once', async () => {
  const { rerender } = await render(Panel, { open: true });
  await until(() => resting(find('.panel')!));
  await rerender({ open: false });
  await frames(3);

  setMotion(false);
  await rerender({ open: true });
  await frames(2);
  expect(see(find('.panel')!)).toMatchObject({ opacity: 1, y: 200 });
});

test('motion_off_passes_by_an_endless_animation', async () => {
  const [endless, usual] = [place('top: 0'), place('top: 0')];
  const turning = endless.animate({ opacity: [0, 1] }, { duration: 1000, iterations: Infinity });
  usual.animate({ opacity: [0, 0.5] }, { duration: 10000, fill: 'forwards' });

  setMotion(false);
  expect(see(usual).opacity).toBe(0.5);
  turning.cancel();
});

test('motion_off_puts_everything_in_place', async () => {
  const rows = await render(Rows, { names: ['Helena', 'Kai', 'Mira'] });
  const panel = await render(Panel, { open: false });
  await render(Flights);
  await until(() => resting(row('Helena')));
  const goal = see(row('Mira')).y;
  await rows.rerender({ names: ['Kai', 'Mira', 'Helena'] });
  await panel.rerender({ open: true });
  fly({ key: 'order', ...card });
  flow({ from: here, to: there });
  await frames(4);
  expect(copies()).toHaveLength(1);
  expect(see(row('Helena')).y).toBeLessThan(goal);

  setMotion(false);
  await frames(2);
  expect(see(row('Helena')).y).toBe(goal);
  expect(see(find('.panel')!)).toMatchObject({ opacity: 1, y: 200 });
  expect(copies()).toEqual([]);
  expect(find('canvas')).toBeNull();

  await rows.rerender({ names: ['Helena', 'Kai', 'Mira'] });
  expect(see(row('Mira')).y).toBe(goal);
  await panel.rerender({ open: false });
  expect(find('.panel')).toBeNull();
  fly({ key: 'late', ...card });
  flow({ from: here, to: there });
  await frames(2);
  expect(copies()).toEqual([]);
  expect(find('canvas')).toBeNull();
  expect(timing()).toMatchObject({ quick: 0, move: 0, slow: 0, guard: 500 });
});

test('system_setting_does_not_switch_motion_off', async () => {
  const features = [{ name: 'prefers-reduced-motion', value: 'reduce' }];
  await cdp().send('Emulation.setEmulatedMedia', { features });
  try {
    expect(matchMedia('(prefers-reduced-motion: reduce)').matches).toBe(true);
    setMotion(true);
    expect(timing()).toMatchObject({ quick: 200, move: 420, slow: 900 });

    const { rerender } = await render(Panel, { open: false });
    await rerender({ open: true });
    await frames(3);
    expect(see(find('.panel')!).opacity).toBeLessThan(1);
  } finally {
    await cdp().send('Emulation.setEmulatedMedia', { features: [] });
  }
});
