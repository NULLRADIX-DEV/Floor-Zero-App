import { expect, test } from 'vitest';
import { curve, milliseconds } from '../src/motion/timing';

test('written_and_built_times_mean_the_same', () => {
  expect(milliseconds('420ms')).toBe(420);
  expect(milliseconds('.42s')).toBe(420);
  expect(milliseconds(' 0s')).toBe(0);
});

test('curve_runs_from_0_to_1_without_going_back', () => {
  const ease = curve('cubic-bezier(.2, 1, .3, 1)');
  const steps = Array.from({ length: 101 }, (_, index) => ease(index / 100));

  expect(steps[0]).toBe(0);
  expect(steps[100]).toBe(1);
  expect(steps).toEqual([...steps].sort((a, b) => a - b));
});
