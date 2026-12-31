import { expect, test } from 'vitest';
import { Quality, type Step } from '../src/office/quality';

const refresh = 1000 / 60;

// what a device needs for a frame at a step: script and time between pictures
type Device = (step: Step, at: number) => [script: number, interval: number];

function run(quality: Quality, device: Device, from: number, seconds: number) {
  const changes: { at: number; step: Step }[] = [];
  let at = from;
  while (at < from + seconds * 1000) {
    const [script, interval] = device(quality.step, at);
    const step = quality.take(script, interval, at);
    if (step) changes.push({ at, step });
    at += interval;
  }
  return changes;
}

const weight = ({ ratio, halfShadows }: Step) => ratio - (halfShadows ? 0.1 : 0);
const slow: Device = (step) => [3, 60 * weight(step)];
const quick: Device = () => [3, refresh];
const sharp = { ratio: 1.5, halfShadows: false };

test('quality_goes_down_and_comes_back', () => {
  const quality = new Quality(2);
  expect(quality.step).toEqual(sharp);

  const down = run(quality, slow, 0, 12);
  expect(down.map((change) => change.step)).toEqual([
    { ratio: 1, halfShadows: false },
    { ratio: 0.8, halfShadows: false },
    { ratio: 0.65, halfShadows: false },
    { ratio: 0.65, halfShadows: true },
  ]);
  // three means of half a second each, not fewer
  expect(down[0]!.at).toBeGreaterThanOrEqual(1500);
  expect(down[0]!.at).toBeLessThan(2200);

  const up = run(quality, quick, 12_000, 30);
  expect(up.map((change) => change.step).at(-1)).toEqual(sharp);
  expect(up[0]!.at - 12_000).toBeGreaterThanOrEqual(5000);
});

test('half_of_the_frames_late_goes_down', () => {
  const quality = new Quality(2);
  let late = false;
  run(quality, (step) => [3, (late = !late) && weight(step) > 1 ? refresh * 2 : refresh], 0, 5);
  expect(quality.step.ratio).toBe(1);
});

test.for([24, 30, 48, 50])('a_screen_of_%s_Hz_keeps_its_sharpness', (rate) => {
  const quality = new Quality(2);
  const changes = run(quality, () => [2, 1000 / rate], 0, 120);
  expect(quality.step).toEqual(sharp);
  expect(changes.length).toBeLessThanOrEqual(2);
});

test('a_step_that_failed_twice_is_left_alone_until_the_size_changes', () => {
  const quality = new Quality(2);
  const device: Device = (step) => [3, weight(step) > 1 ? 34 : refresh];
  const changes = run(quality, device, 0, 600);
  expect(changes.filter((change) => change.step.ratio === 1.5)).toHaveLength(2);
  expect(quality.step.ratio).toBe(1);
  quality.resized();
  expect(run(quality, device, 600_000, 20).map((change) => change.step.ratio)).toContain(1.5);
});

test('quality_does_not_flutter', () => {
  const quality = new Quality(2);
  const changes = [];
  for (let second = 0; second < 60; second += 1)
    changes.push(...run(quality, second % 2 ? () => [3, 30] : quick, second * 1000, 1));
  expect(changes.length).toBeLessThanOrEqual(2);

  const times = run(new Quality(2), slow, 0, 20).map((change) => change.at);
  for (let i = 1; i < times.length; i += 1)
    expect(times[i]! - times[i - 1]!).toBeGreaterThanOrEqual(2000);
});

test('quality_stays_between_the_limits', () => {
  expect(run(new Quality(2), () => [15, refresh], 0, 30)).toEqual([]);
});

test('quality_never_goes_above_the_device', () => {
  const quality = new Quality(1);
  expect(quality.step).toEqual({ ratio: 1, halfShadows: false });
  expect(run(quality, slow, 0, 12).map((change) => change.step.ratio)).toEqual([0.8, 0.65, 0.65]);
  expect(run(quality, quick, 12_000, 30).at(-1)!.step).toEqual({ ratio: 1, halfShadows: false });
  expect(new Quality(0.5).step).toEqual({ ratio: 0.5, halfShadows: false });
});

test('a_very_long_frame_does_not_count', () => {
  const quality = new Quality(2);
  for (let at = 0; at < 10_000; at += 300) expect(quality.take(3, 250, at)).toBeNull();
  expect(quality.step).toEqual(sharp);
});

test('a_pause_in_drawing_is_no_calm_time', () => {
  const quality = new Quality(2);
  run(quality, slow, 0, 2.5);
  expect(quality.step.ratio).toBe(1);
  run(quality, quick, 2500, 3);
  expect(run(quality, quick, 60_000, 4)).toEqual([]);
});
