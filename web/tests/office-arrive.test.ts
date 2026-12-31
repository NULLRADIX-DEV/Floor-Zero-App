import { expect, test } from 'vitest';

import { lowestSole } from '../src/office/figure/sole';
import { archiveSpots, pauseSpots, planningSpots } from '../src/office/floor/spots';
import { arrivals, frame } from './support/arrivals';

const spots = [...pauseSpots, ...archiveSpots, planningSpots[0]!].filter((spot) => !spot.seat);
const ways = arrivals(spots);

test('arriving_the_feet_do_not_skate', () => {
  const skated = ways.map((way) => way.skate(way.stands - 40, way.stands));
  const mean = skated.reduce((sum, value) => sum + value, 0) / skated.length;

  expect(ways.length).toBeGreaterThan(100);
  expect(mean).toBeLessThan(0.1);
  expect(skated.filter((value) => value > 0.2).length / skated.length).toBeLessThan(0.05);
});

test('arriving_the_feet_are_together_when_the_body_stands', () => {
  const open = ways.filter((way) => {
    const [left, right] = way.frames[way.stands + Math.round(0.25 / frame)]!.feet;
    return Math.abs(left!.z - right!.z) > 0.12 || Math.max(left!.y, right!.y) > 0.05;
  });

  expect(open.length / ways.length).toBeLessThan(0.03);
});

test('arriving_no_sole_goes_into_the_floor', () => {
  for (const way of ways)
    for (const moment of way.frames.slice(way.stands - 40))
      expect(lowestSole(moment.pose)).toBeGreaterThan(-0.012);
});

test('arriving_takes_the_speed_of_the_way_itself', () => {
  // a short way must not be walked on after the body has stopped
  const late = ways.map((way) => {
    const still = way.frames.findIndex(
      (moment, index) => index >= way.stands && moment.feet.every((foot) => foot.y < 0.02),
    );
    return (still - way.stands) * frame;
  });

  expect(Math.max(...late)).toBeLessThan(0.6);
});
