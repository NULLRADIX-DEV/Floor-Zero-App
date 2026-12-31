import { expect, test } from 'vitest';
import { strengthOf, strideOf, walkPose } from '../src/office/figure/gait';
import { Joint, poseSize, type PoseOf } from '../src/office/figure/pose';
import type { Pose } from '../src/office/figure/poseId';
import { poses } from '../src/office/figure/poses';
import { pace } from '../src/motion/pace';
import { poseAt, posed } from './support/figurePoints';
import { measureSlide } from './support/measureSlide';

const joints = Object.values(Joint);
const speeds = [pace.walk, pace.stroll, pace.run];

function gait(phase: number, speed: number, seed = 1.37): Pose {
  const out = new Float32Array(poseSize);
  walkPose(out, phase, strengthOf(speed), seed);
  return out;
}

function walking(speed: number): PoseOf {
  return (out, time, seed) =>
    walkPose(out, time * speed * strideOf(speed), strengthOf(speed), seed);
}

const slideAt = (speed: number) =>
  measureSlide((phase) => gait(phase, speed), speed, strideOf(speed));

test('strength_follows_the_speed', () => {
  expect(strengthOf(0)).toBe(0);
  expect(strengthOf(pace.walk / 2)).toBeCloseTo(0.5, 9);
  expect(strengthOf(pace.walk)).toBe(1);
  expect(strengthOf(pace.stroll)).toBeGreaterThan(1);
  expect(strengthOf(pace.stroll)).toBeLessThan(1.15);
  expect(strengthOf(pace.run)).toBeCloseTo(1.45, 9);
  expect(strengthOf(2 * pace.run)).toBeCloseTo(1.45, 9);
});

test('the_way_per_step_grows_with_the_speed', () => {
  expect(strideOf(pace.walk)).toBeCloseTo(pace.stride, 9);
  expect(strideOf(pace.run)).toBeCloseTo(pace.runStride, 9);
  let before = strideOf(0);
  for (let speed = 0; speed <= pace.run; speed += 0.01) {
    expect(strideOf(speed)).toBeLessThanOrEqual(before + 1e-9);
    expect(before - strideOf(speed)).toBeLessThan(0.03);
    before = strideOf(speed);
  }
  expect((pace.run * strideOf(pace.run)) / Math.PI).toBeLessThan(3.1);
});

test('foot_hardly_slides', () => {
  for (const speed of speeds) {
    const slide = slideAt(speed);
    expect(slide.mean, `at ${speed}`).toBeLessThan(speed > pace.stroll ? 0.2 : 0.15);
    expect(slide.lowest, `at ${speed}`).toBeGreaterThan(-0.012);
    if (speed <= pace.stroll) expect(slide.highest, `at ${speed}`).toBeLessThan(0.02);
  }
});

test('running_has_both_feet_in_the_air_walking_never', () => {
  expect(slideAt(pace.walk).flight).toBeLessThan(0.03);
  expect(slideAt(pace.run).flight).toBeGreaterThan(0.25);
  expect(slideAt(pace.run).highest).toBeGreaterThan(0.025);
});

test('head_does_not_bounce', () => {
  expect(slideAt(pace.walk).bob).toBeLessThan(0.035);
  expect(slideAt(pace.run).bob).toBeLessThan(0.075);
});

test('standing_still_does_not_step', () => {
  const still = poseAt(poses.stand, 0, 1.37);

  for (let phase = 0; phase < 13; phase += 0.1) expect(gait(phase, 0)).toEqual(still);
});

test('joints_change_smoothly_with_the_strength', () => {
  for (let phase = 0; phase < 6.3; phase += 0.4) {
    let before = gait(phase, 0);
    for (let speed = 0.01; speed <= pace.run; speed += 0.01) {
      const now = gait(phase, speed);
      for (const joint of joints) expect(Math.abs(now[joint]! - before[joint]!)).toBeLessThan(0.05);
      before = now;
    }
  }
});

test('knee_is_soft_when_the_foot_lands', () => {
  const landing = gait(0, pace.walk);
  const loaded = gait(2 * Math.PI * 0.08, pace.walk);

  expect(landing[Joint.thighLeft]).toBeLessThan(-0.2);
  expect(landing[Joint.kneeLeft]).toBeGreaterThan(0.1);
  expect(landing[Joint.kneeLeft]).toBeLessThan(0.6);
  expect(loaded[Joint.kneeLeft]).toBeGreaterThan(landing[Joint.kneeLeft]!);
});

test('arms_and_shoulders_swing_against_the_legs', () => {
  for (const speed of speeds) {
    const leftAhead = gait(0, speed);
    const rightAhead = gait(Math.PI, speed);

    expect(leftAhead[Joint.turn]).toBeGreaterThan(0.06);
    expect(rightAhead[Joint.turn]).toBeLessThan(-0.06);
    expect(leftAhead[Joint.headTurn]).toBeCloseTo(-leftAhead[Joint.turn]!, 6);
    expect(leftAhead[Joint.armLeftPitch]).toBeGreaterThan(0.2);
    expect(leftAhead[Joint.armRightPitch]).toBeLessThan(-0.25);
    expect(rightAhead[Joint.armLeftPitch]).toBeLessThan(-0.25);
    expect(rightAhead[Joint.armRightPitch]).toBeGreaterThan(0.2);
  }
  const left = posed(gait(0, pace.walk));
  expect(left('shinLeft', 0, -0.48).z).toBeGreaterThan(left('shinRight', 0, -0.48).z);
});

test('the_hip_drops_on_the_side_that_swings', () => {
  const higher = (phase: number) => {
    const point = posed(gait(phase, pace.walk));
    return point('thighLeft').y - point('thighRight').y;
  };

  expect(higher(Math.PI / 2)).toBeGreaterThan(0.002);
  expect(higher((3 * Math.PI) / 2)).toBeLessThan(-0.002);
});

test('a_runner_leans_bends_the_arms_and_kicks', () => {
  const walk = gait(0.3, pace.walk);
  const run = gait(0.3, pace.run);
  const kick = (speed: number) =>
    Math.max(
      ...Array.from({ length: 60 }, (_, index) => gait(index / 9.55, speed)[Joint.kneeLeft]!),
    );

  expect(run[Joint.lean]).toBeGreaterThan(walk[Joint.lean]! + 0.08);
  expect(run[Joint.elbowLeft]).toBeLessThan(-1.2);
  expect(run[Joint.elbowRight]).toBeLessThan(-1.2);
  expect(kick(pace.run)).toBeGreaterThan(kick(pace.walk) + 0.4);
});

test('gait_is_smooth_and_bends_the_right_way', () => {
  const step = 1 / 240;
  for (const speed of speeds) {
    const pose = walking(speed);
    let before = poseAt(pose, 0, 1.37);
    let fastest = 0;
    for (let time = step; time < 3; time += step) {
      const now = poseAt(pose, time, 1.37);
      for (const joint of joints)
        fastest = Math.max(fastest, Math.abs(now[joint]! - before[joint]!) / step);
      expect(Math.min(now[Joint.kneeLeft]!, now[Joint.kneeRight]!)).toBeGreaterThanOrEqual(0);
      expect(Math.max(now[Joint.kneeLeft]!, now[Joint.kneeRight]!)).toBeLessThan(2.3);
      expect(Math.max(now[Joint.elbowLeft]!, now[Joint.elbowRight]!)).toBeLessThanOrEqual(0.001);
      before = now;
    }
    expect(fastest, `at ${speed}`).toBeLessThan(speed === pace.run ? 30 : 20);
  }
});
