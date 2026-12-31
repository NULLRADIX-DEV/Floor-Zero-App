import { expect, test } from 'vitest';
import { pull, pullAngle, settle, type Spring } from '../src/motion/spring';

const rate = 9;

function run(spring: Spring, goal: number, seconds: number, steps: number, move = pull): Spring {
  for (let step = 0; step < steps; step += 1) move(spring, goal, rate, seconds / steps);
  return spring;
}

test('spring_does_not_depend_on_the_step', () => {
  const once = run({ value: 0.3, speed: 2 }, 1, 0.1, 1);
  const often = run({ value: 0.3, speed: 2 }, 1, 0.1, 10);

  expect(often.value).toBeCloseTo(once.value, 12);
  expect(often.speed).toBeCloseTo(once.speed, 12);
  expect(once.value).not.toBeCloseTo(0.3, 2);
});

test('spring_never_overshoots_from_rest', () => {
  const spring = { value: 0, speed: 0 };
  let before = 0;
  for (let step = 0; step < 400; step += 1) {
    pull(spring, 1, rate, 0.01);
    expect(spring.value).toBeGreaterThanOrEqual(before);
    expect(spring.value).toBeLessThanOrEqual(1);
    before = spring.value;
  }
  expect(spring.value).toBeCloseTo(1, 9);
});

test('turned_spring_keeps_place_and_speed', () => {
  const spring = run({ value: 0, speed: 0 }, 1, 0.1, 10);
  const { value, speed } = spring;

  pull(spring, -1, rate, 0);
  expect(spring).toEqual({ value, speed });

  pull(spring, -1, rate, 0.0001);
  expect(spring.value).toBeCloseTo(value, 3);
  expect(spring.speed).toBeCloseTo(speed, 1);

  settle(spring, -1);
  expect(spring).toEqual({ value: -1, speed: 0 });
});

function turn(from: number, goal: number) {
  const spring = { value: from, speed: 0 };
  let way = 0;
  for (let step = 0; step < 300; step += 1) {
    const before = spring.value;
    pullAngle(spring, goal, rate, 0.01);
    way += Math.abs(spring.value - before);
  }
  return { value: spring.value, way };
}

test('angle_takes_the_short_way', () => {
  for (const [from, goal, shortWay] of [
    [3, -3, 2 * Math.PI - 6],
    [-3, 3, 2 * Math.PI - 6],
    [0, -0.5, 0.5],
  ] as const) {
    const { value, way } = turn(from, goal);

    expect(way).toBeCloseTo(shortWay, 6);
    expect(Math.cos(value)).toBeCloseTo(Math.cos(goal), 9);
    expect(Math.sin(value)).toBeCloseTo(Math.sin(goal), 9);
  }

  const far = { value: 40 * Math.PI, speed: 0 };
  run(far, 0.5, 3, 300, pullAngle);
  expect(far.value).toBeCloseTo(40 * Math.PI + 0.5, 6);
});
