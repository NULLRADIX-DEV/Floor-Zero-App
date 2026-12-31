import { expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { ViewSwitch } from '../src/office/views/switch';

function view(id: string) {
  let arrive!: () => void;
  const ready = new Promise<void>((done) => (arrive = done));
  const shares: number[] = [];
  const share = (part: number) => void shares.push(part);
  return { id, ready, share, shares, arrive, now: () => shares.at(-1)! };
}

async function office(...ids: string[]) {
  const views = ids.map(view);
  for (const one of views) one.arrive();
  const switcher = new ViewSwitch(views);
  await Promise.resolve();
  return { views, switcher };
}

const half = pace.viewChange / 2;

test('the_first_view_shows', async () => {
  const { views } = await office('solid', 'dots');
  expect(views.map((one) => one.now())).toEqual([1, 0]);
});

test('view_can_turn_round_half_way', async () => {
  const { views, switcher } = await office('solid', 'dots');
  const [solid, dots] = views;
  switcher.want('dots');
  expect(switcher.step(half * 0.8, false)).toBe(true);
  const reached = dots!.now();
  expect(reached).toBeGreaterThan(0);
  expect(reached).toBeLessThan(1);
  expect(solid!.now()).toBeCloseTo(1 - reached);
  expect(switcher.heading).toEqual({ id: 'dots', share: reached });

  switcher.want('solid');
  switcher.step(0.001, false);
  expect(dots!.now()).toBeCloseTo(reached, 2);
  expect(switcher.heading.id).toBe('solid');
  switcher.step(half * 0.8, false);
  expect(dots!.now()).toBeCloseTo(0);
  expect(solid!.now()).toBeCloseTo(1);
  expect(switcher.step(0.1, false)).toBe(false);
});

test('the_change_takes_its_time_and_glides', async () => {
  const { views, switcher } = await office('solid', 'dots');
  switcher.want('dots');
  switcher.step(pace.viewChange / 4, false);
  expect(views[1]!.now()).toBeCloseTo(0.15625);
  switcher.step(pace.viewChange * 0.75, false);
  expect(views[1]!.now()).toBe(1);
});

test('without_motion_it_changes_at_once', async () => {
  const { views, switcher } = await office('solid', 'dots');
  switcher.want('dots');
  switcher.step(0, true);
  expect(views.map((one) => one.now())).toEqual([0, 1]);
});

test('a_view_that_is_not_ready_is_waited_for', async () => {
  const solid = view('solid');
  const dots = view('dots');
  solid.arrive();
  const switcher = new ViewSwitch([solid, dots]);
  switcher.want('dots');
  await Promise.resolve();
  expect(switcher.step(1, false)).toBe(false);
  expect(switcher.heading.id).toBe('solid');
  dots.arrive();
  await Promise.resolve();
  expect(switcher.step(half, false)).toBe(true);
  expect(switcher.heading.id).toBe('dots');
});

test('third_view_can_be_added', async () => {
  const { views, switcher } = await office('solid', 'dots', 'third');
  switcher.want('third');
  switcher.step(pace.viewChange, false);
  expect(views.map((one) => one.now())).toEqual([0, 0, 1]);
});

test('an_unknown_view_changes_nothing', async () => {
  const { switcher } = await office('solid');
  switcher.want('dots');
  expect(switcher.step(1, false)).toBe(false);
  expect(switcher.wanted).toBe('solid');
});
