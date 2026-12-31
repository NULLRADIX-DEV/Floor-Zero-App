import { expect, test } from 'vitest';
import { between, pieceKey, randomOf } from '../src/office/random';
import { linear, tone } from '../src/office/tone';
import { read } from './support/source';

test('packages_are_exact', () => {
  const { dependencies, devDependencies } = JSON.parse(read('package.json'));

  expect(dependencies.three).toBe('0.188.0');
  expect(devDependencies['@types/three']).toBe('0.188.0');
  for (const version of Object.values({ ...dependencies, ...devDependencies }))
    expect(version).toMatch(/^\d+\.\d+\.\d+$/);
});

test('same_key_gives_the_same_numbers', () => {
  const draw = (key: string) => Array.from({ length: 50 }, randomOf(key));

  expect(draw('desk:1:2')).toEqual(draw('desk:1:2'));
  expect(draw('desk:1:2')).not.toEqual(draw('desk:2:1'));
  for (const value of draw('desk:1:2')) {
    expect(value).toBeGreaterThanOrEqual(0);
    expect(value).toBeLessThan(1);
  }
  expect(between(() => 0.25, 2, 10)).toBe(4);
});

test('first_numbers_match_the_reference', () => {
  const random = randomOf(pieceKey('plant', 0.7, 0.8));

  expect([random(), random(), random()]).toEqual([
    0.10447739576920867, 0.4732607149053365, 0.527545778080821,
  ]);
  expect(pieceKey('chair', 7, 11.0499999)).toBe('chair:7:11.05');
  expect(pieceKey('chair', 0.1 + 0.2, 30)).toBe('chair:0.3:30');
});

test('tone_stays_grey', () => {
  expect(tone(0)).toBe('#000002');
  expect(tone(15 / 255)).toBe('#0f0f11');
  expect(tone(1)).toBe('#ffffff');
  expect(tone(2)).toBe('#ffffff');
  expect(tone(-1, 0)).toBe('#000000');
  expect(tone(0.5, 0)).toBe('#808080');

  expect(linear(0)).toBe(0);
  expect(linear(0.04)).toBeCloseTo(0.04 / 12.92, 12);
  expect(linear(0.5)).toBeCloseTo(0.21404114, 8);
  expect(linear(1)).toBeCloseTo(1, 12);
});
