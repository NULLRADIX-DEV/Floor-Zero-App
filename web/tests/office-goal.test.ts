import { expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { goalOf, type Goal } from '../src/office/sim/goal';
import { Steady } from '../src/office/sim/steady';
import type { Activity } from '../src/office/state';
import { person } from './support/officePeople';

const now = 1_000_000_000;
const since = (seconds: number) => now - seconds * 1000;
const goal = (activity: Activity, seconds = 0, partner: string | null = null) =>
  goalOf(person('backend', { activity, since: since(seconds), partner }), now);

const take = (steady: Steady, next: () => Goal, seconds: number, step = 0.1) => {
  let held = steady.take(next(), 0);
  for (let passed = step; passed <= seconds + 1e-9; passed += step)
    held = steady.take(next(), step);
  return held;
};

test('every_activity_has_a_goal', () => {
  const table: [Activity, number, string | null, Partial<Goal>][] = [
    ['writing', 0, null, { where: 'desk', pose: 'type' }],
    ['running', 0, null, { where: 'desk', pose: 'read' }],
    ['searching', 0, null, { where: 'desk', pose: 'read' }],
    ['thinking', 0, null, { where: 'desk', pose: 'think' }],
    ['planning', 0, null, { where: 'planning', pose: null }],
    ['reviewing', 0, 'tester', { where: 'behind', pose: null, partner: 'tester' }],
    ['reviewing', 0, null, { where: 'desk', pose: 'read' }],
    ['talking', 0, 'tester', { where: 'stay', pose: 'talk', partner: 'tester' }],
    ['waiting', 0, null, { where: 'desk', pose: 'rest' }],
    ['free', 0, null, { where: 'pause', pose: null }],
  ];

  for (const [activity, seconds, partner, wanted] of table)
    expect(goal(activity, seconds, partner), activity).toMatchObject({ urgent: false, ...wanted });
});

test('waiting_for_the_ceo_wins_over_everything', () => {
  for (const activity of ['writing', 'searching', 'planning', 'talking', 'free'] as const)
    expect(goalOf(person('backend', { activity, hand: true, since: since(500) }), now)).toEqual({
      where: 'desk',
      pose: 'hand',
      partner: null,
      urgent: true,
    });
});

test('short_search_stays_at_the_desk', () => {
  expect(goal('searching', pace.longSearch - 1)).toMatchObject({ where: 'desk', pose: 'read' });
});

test('long_search_goes_to_the_archive', () => {
  expect(goal('searching', pace.longSearch)).toMatchObject({ where: 'archive', pose: null });
});

test('long_thought_leans_back', () => {
  expect(goal('thinking', pace.longThought - 1).pose).toBe('think');
  expect(goal('thinking', pace.longThought).pose).toBe('lean');
});

test('reviewer_stands_behind_the_partner', () => {
  expect(goal('reviewing', 0, 'frontend')).toEqual({
    where: 'behind',
    pose: null,
    partner: 'frontend',
    urgent: false,
  });
});

test('reviewer_without_a_partner_sits', () => {
  expect(goal('reviewing')).toMatchObject({ where: 'desk', pose: 'read', partner: null });
});

test('flicker_does_not_move_anybody', () => {
  const steady = new Steady(goal('writing'));

  for (let tick = 0; tick < 600; tick += 1) {
    const activity = Math.floor(tick / 10) % 2 === 0 ? 'running' : 'writing';
    expect(steady.take(goal(activity), 0.1).where).toBe('desk');
  }
});

test('a_new_pose_and_a_new_place_wait_their_time', () => {
  const steady = new Steady(goal('writing'));

  expect(take(steady, () => goal('running'), pace.steadyPose - 0.1).pose).toBe('type');
  expect(steady.take(goal('running'), 0.2).pose).toBe('read');
  expect(take(steady, () => goal('planning'), pace.steadyPlace - 0.1).where).toBe('desk');
  expect(steady.take(goal('planning'), 0.2).where).toBe('planning');
});

test('a_change_of_place_in_between_starts_the_wait_again', () => {
  const steady = new Steady(goal('writing'));

  take(steady, () => goal('planning'), 1.5);
  take(steady, () => goal('free'), 1.5);

  expect(take(steady, () => goal('planning'), 1.5).where).toBe('desk');
  expect(take(steady, () => goal('planning'), 1).where).toBe('planning');
});

test('a_pose_for_the_old_place_counts_while_the_place_waits', () => {
  const steady = new Steady(goal('writing'));

  take(steady, () => goal('running'), 0.3);
  const held = take(steady, () => goal('planning'), 0.5);

  expect(held).toMatchObject({ where: 'desk', pose: 'read' });
});

test('a_search_keeps_its_start_over_short_breaks', () => {
  const steady = new Steady(goal('writing'));
  let held = goal('writing');

  for (let tick = 0; tick < 400; tick += 1) {
    const searching = tick % 50 < 40;
    const next = searching ? goal('searching', (tick % 50) / 10) : goal('running');
    held = steady.take(next, 0.1);
  }

  expect(held.where).toBe('archive');
});

test('a_long_break_starts_the_search_again', () => {
  const steady = new Steady(goal('searching', pace.longSearch - 1));

  take(steady, () => goal('running'), pace.steadyPlace + 1);

  expect(take(steady, () => goal('searching'), 5).where).toBe('desk');
});

test('hand_counts_at_once', () => {
  const steady = new Steady(goal('free'));
  const hand = goalOf(person('backend', { activity: 'waiting', hand: true }), now);

  expect(steady.take(hand, 0.016)).toEqual(hand);
});

test('work_ends_a_pause_at_once', () => {
  const steady = new Steady(goal('free'));

  expect(steady.take(goal('writing'), 0.016)).toMatchObject({ where: 'desk', pose: 'type' });
});

test('a_place_that_comes_and_goes_does_not_move_anybody', () => {
  const steady = new Steady(goal('writing'));

  for (let tick = 0; tick < 600; tick += 1) {
    const activity = Math.floor(tick / 10) % 2 === 0 ? 'planning' : 'writing';
    expect(steady.take(goal(activity), 0.1).where).toBe('desk');
  }
});

test('another_partner_is_another_place', () => {
  const steady = new Steady(goal('reviewing', 0, 'a'));
  const other = () => goal('reviewing', 0, 'b');

  expect(take(steady, other, pace.steadyPlace - 0.2).partner).toBe('a');
  expect(take(steady, other, 0.4).partner).toBe('b');
});

test('somebody_else_to_talk_to_counts_as_a_new_pose', () => {
  const steady = new Steady(goal('talking', 0, 'a'));

  expect(take(steady, () => goal('talking', 0, 'b'), pace.steadyPose + 0.1).partner).toBe('b');
});

test('the_latest_goal_of_a_waiting_place_counts', () => {
  const steady = new Steady(goal('planning'));

  take(steady, () => goal('writing'), 1);

  expect(take(steady, () => goal('running'), 1.5)).toMatchObject({ where: 'desk', pose: 'read' });
});

test('a_talk_does_not_end_a_pause_at_once', () => {
  const steady = new Steady(goal('free'));

  expect(steady.take(goal('talking'), 0.1).where).toBe('pause');
});

test('work_after_a_talk_in_the_pause_room_does_not_wait', () => {
  const steady = new Steady(goal('free'));

  expect(take(steady, () => goal('talking'), pace.steadyPlace + 0.1).where).toBe('stay');
  expect(steady.take(goal('writing'), 0.016).where).toBe('desk');
});

test('work_after_a_talk_at_the_desk_waits', () => {
  const steady = new Steady(goal('writing'));

  expect(take(steady, () => goal('talking'), pace.steadyPlace + 0.1).where).toBe('stay');
  expect(steady.take(goal('planning'), 0.1).where).toBe('stay');
});
