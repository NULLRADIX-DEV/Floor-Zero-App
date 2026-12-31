import { expect, test } from 'vitest';
import { Blend } from '../src/office/figure/blend';
import { lowestSole } from '../src/office/figure/sole';
import { Joint, poseSize } from '../src/office/figure/pose';
import { poses } from '../src/office/figure/poses';
import { Walk } from '../src/office/figure/walk';
import { pace } from '../src/motion/pace';
import { poseAt } from './support/figurePoints';
import { frame, glided, largestJump, trip, walked, type Moment } from './support/walking';

const speeds = [pace.walk, pace.stroll, pace.run];
const ways = [0.3, 0.6, 1, 1.7, 2.3, 3.1, 6];
const jumpLimit = (speed: number) => (speed > pace.stroll ? 12 : 4);

function together(moment: Moment): void {
  const [left, right] = moment.feet;
  expect(Math.abs(left![1]!.z - right![1]!.z)).toBeLessThan(0.02);
  for (const foot of [left!, right!]) expect(Math.abs(foot[1]!.y)).toBeLessThan(0.012);
}

// speeds up like a body until the frame in which it stops
const stopped = (top: number, frames: number) => [
  ...Array.from({ length: frames }, (_, index) =>
    Math.min(top, (index + 1) * pace.speedUp * frame),
  ),
  ...new Array<number>(90).fill(0),
];

const sinks = (moments: readonly Moment[]) =>
  Math.min(...moments.map((moment) => lowestSole(moment.pose)));

test('a_figure_that_never_walked_stands', () => {
  const [moment] = walked([0]);

  expect(moment!.pose).toEqual(poseAt(poses.stand, 0, 1.37));
  expect(new Walk(1.37).standing).toBe(true);
});

test('trip_starts_and_ends_with_the_feet_on_their_places', () => {
  for (const top of speeds)
    for (const way of ways) {
      const moments = walked(trip(top, way));
      const braking = moments.findIndex(
        (moment, index) => index > 0 && moment.speed < moments[index - 1]!.speed,
      );
      const name = `${way} m at ${top}`;

      expect(glided(moments.slice(0, 36)), `start ${name}`).toBeLessThan(0.15);
      expect(glided(moments.slice(braking)), `stop ${name}`).toBeLessThan(0.32);
      expect(sinks(moments), name).toBeGreaterThan(-0.012);
      expect(largestJump(moments), name).toBeLessThanOrEqual(jumpLimit(top));
      together(moments.at(-1)!);
    }
});

test('stopping_from_one_frame_to_the_next_does_not_jump', () => {
  for (const top of speeds)
    for (let frames = 1; frames < 160; frames += 3) {
      const moments = walked(stopped(top, frames));
      const name = `${frames} frames at ${top}`;

      expect(largestJump(moments), name).toBeLessThanOrEqual(jumpLimit(top) + 1);
      // a body frozen in mid stride still has to draw its feet together
      expect(glided(moments.slice(frames)), name).toBeLessThan(top > pace.stroll ? 0.55 : 0.3);
      expect(sinks(moments), name).toBeGreaterThan(-0.012);
      together(moments.at(-1)!);
    }
});

test('a_new_goal_at_any_moment_does_not_jump', () => {
  const tempo = [0, 0.3, pace.walk, 0, pace.run, pace.stroll, 0, pace.walk];
  for (const length of [2, 5, 11, 23, 47]) {
    let speed = 0;
    const moments = walked(
      Array.from({ length: 900 }, (_, index) => {
        const wanted = tempo[Math.floor(index / length) % 8]!;
        speed = wanted === 0 ? 0 : Math.min(wanted, speed + pace.speedUp * frame);
        return speed;
      }),
    );

    expect(largestJump(moments), `every ${length}`).toBeLessThanOrEqual(12);
    expect(sinks(moments), `every ${length}`).toBeGreaterThan(-0.02);
    for (const moment of moments) {
      expect(moment.pose[Joint.kneeLeft]).toBeGreaterThanOrEqual(-0.001);
      expect(moment.pose[Joint.kneeRight]).toBeGreaterThanOrEqual(-0.001);
    }
  }
});

test('the_way_goes_on_without_gliding', () => {
  for (const top of speeds) {
    const moments = walked(new Array<number>(300).fill(top)).slice(60);

    expect(glided(moments) / (moments.length * frame), `at ${top}`).toBeLessThan(0.16);
  }
});

test('walk_joins_the_blend_with_momentum', () => {
  for (const id of ['stand', 'type', 'hold', 'rest'] as const) {
    const walk = new Walk(1.37);
    const blend = new Blend(id, 1.37);
    const pose = new Float32Array(poseSize);
    const speedsOf = [...trip(pace.walk, 1.6), ...new Array<number>(30).fill(pace.run)];
    let before = Float32Array.from(blend.pose);
    let speed = new Float32Array(poseSize);
    let jump = 0;
    let time = 4;
    blend.settle(time);
    const run = (next: number) => {
      time += frame;
      walk.step(next, frame);
      blend.step(time, frame);
      pose.forEach((_, joint) => {
        const now = (blend.pose[joint]! - before[joint]!) / frame;
        if (time > 4 + 2 * frame) jump = Math.max(jump, Math.abs(now - speed[joint]!));
        speed[joint] = now;
      });
      before = Float32Array.from(blend.pose);
    };
    run(0);
    run(0);
    blend.follow(walk.pose);
    expect(blend.shown).toBe('stand');
    for (const next of speedsOf.slice(0, 40)) run(next);
    blend.change(id);
    for (let index = 0; index < 60; index += 1) run(0);
    blend.follow(walk.pose);
    for (const next of speedsOf.slice(0, 50)) run(next);
    // the caller has already stopped when the blend takes over
    run(0);
    blend.change(id);
    for (let index = 0; index < 60; index += 1) run(0);

    expect(jump, id).toBeLessThanOrEqual(4);
  }
});

test('followed_walk_is_shown_as_it_is', () => {
  const walk = new Walk(1.37);
  const blend = new Blend('stand', 1.37);
  const pose = new Float32Array(poseSize);
  blend.follow(walk.pose);
  for (let index = 1; index <= 360; index += 1) {
    walk.step(pace.walk, frame);
    blend.step(index * frame, frame);
  }
  walk.pose(pose, 0, 0);

  expect(blend.pose).toEqual(pose);
});
