import { describe, expect, it } from 'vitest';
import { cellAt, cellCentre, open } from '../src/office/floor/grid';
import { route, type Route } from '../src/office/floor/route';
import { search } from '../src/office/floor/search';
import type { Point } from '../src/office/floor/shapes';
import { clearanceAt, places, samples, step, turn } from './support/officeWays';
import { referenceWork } from './support/referenceWork';

const pairs = places.flatMap((from, index) => places.slice(index + 1).map((to) => [from, to]));
const shares = Array.from({ length: 8 }, (_, share) => ({
  share,
  some: pairs.filter((_, index) => index % 8 === share),
}));

function timed(work: () => void): number {
  const start = performance.now();
  work();
  return performance.now() - start;
}

// every third pair, there and back, walked once
const walked = pairs
  .filter((_, index) => index % 3 === 0)
  .map(([from, to]) => {
    const [there, back] = [route(from!, to!)!, route(to!, from!)!];
    return { name: `${from!.id} to ${to!.id}`, there: samples(there), back: samples(back) };
  });
const all = walked.flatMap(({ name, there, back }) => [
  { name, points: there },
  { name: `${name}, back`, points: back },
]);

// samples further than 0.6 m from both ends
const under = Math.round(0.6 / step);
const awayFromEnds = <T>(points: readonly T[]): T[] => points.slice(under, -under);

// where the floor forces a corner sharper than 0.35 m
const tight: readonly Point[] = [
  { x: 12, z: 6.7 }, // out of the planning door and at once along its wall
  { x: 5.1, z: 10.1 }, // from the aisle beside dev-2 round the end of its desk
  { x: 11.6, z: 10.2 }, // round to the place behind the development manager
  { x: 6, z: 15.1 }, // round the desk a metre before the seat of dev-7
  { x: 3.8, z: 21 }, // round the desk a metre before the seat of dev-12
];

const corridors = [
  { left: 0, back: 7, right: 34, front: 9 },
  { left: 15, back: 9, right: 17, front: 22.4 },
];

describe('office routes', () => {
  it.for(shares)('every_spot_can_be_reached_from_every_other $share', ({ some }) => {
    const unreached = some.filter(([from, to]) => !route(from!, to!));

    expect(unreached.map(([from, to]) => `${from!.id} to ${to!.id}`)).toEqual([]);
  });

  it('route_starts_and_ends_where_asked', () => {
    const [from, to] = [places[0]!, places.at(-1)!];
    const way = route(from, to)!;

    expect(way.at(0).x).toBeCloseTo(from.x);
    expect(way.at(0).z).toBeCloseTo(from.z);
    expect(way.at(way.length + 1).x).toBeCloseTo(to.x);
    expect(way.at(way.length + 1).z).toBeCloseTo(to.z);
  });

  it('way_to_where_one_stands_has_no_length', () => {
    expect(route(places[0]!, places[0]!)!.length).toBe(0);
  });

  it('route_is_continuous', () => {
    const jumping = all.filter(({ points }) =>
      points
        .slice(1)
        .some(
          (point, i) => Math.hypot(point.x - points[i]!.x, point.z - points[i]!.z) > step * 1.5,
        ),
    );

    expect(jumping.map((one) => one.name)).toEqual([]);
  });

  it('route_never_crosses_furniture', () => {
    const crossing = all.filter(({ points }) => points.some((point) => clearanceAt(point) < 0));

    expect(crossing.map((one) => one.name)).toEqual([]);
  });

  it('route_keeps_off_furniture', () => {
    const scraping = all.filter(({ points }) =>
      awayFromEnds(points).some((point) => clearanceAt(point) < 0.15),
    );

    expect(scraping.length / all.length).toBeLessThanOrEqual(0.1);
  });

  it('route_has_no_kink', () => {
    const kinked = all.filter(({ points }) =>
      points.slice(1).some((point, i) => turn(points[i]!.yaw, point.yaw) > 0.35),
    );

    expect(kinked.map((one) => one.name)).toEqual([]);
  });

  it('corners_have_a_radius_of_35_centimetres', () => {
    const sharp = all.flatMap(({ name, points }) =>
      awayFromEnds(points)
        .slice(1)
        .filter((point, i) => turn(awayFromEnds(points)[i]!.yaw, point.yaw) > 0.145)
        .filter((point) => tight.every((at) => Math.hypot(at.x - point.x, at.z - point.z) > 0.8))
        .map((point) => `${name} at ${point.x.toFixed(1)} / ${point.z.toFixed(1)}`)
        .slice(0, 1),
    );

    expect(sharp).toEqual([]);
  });

  it('opposite_ways_stay_apart', () => {
    for (const area of corridors) {
      const inside = (point: Point) =>
        point.x > area.left && point.x < area.right && point.z > area.back && point.z < area.front;
      let [common, close] = [0, 0];
      for (const { there, back } of walked) {
        const home = back.filter(inside);
        for (const point of awayFromEnds(there).filter(inside)) {
          common += 1;
          if (home.some((other) => Math.hypot(point.x - other.x, point.z - other.z) < 0.3))
            close += 1;
        }
      }

      expect(common).toBeGreaterThan(1000);
      expect(close / common).toBeLessThanOrEqual(0.05);
    }
  });

  it('people_keep_to_the_right', () => {
    const [west, east] = [
      { x: 2, z: 8.1 },
      { x: 30, z: 8.1 },
    ];
    const depthAt = (way: Route, x: number) =>
      samples(way).find((point) => Math.abs(point.x - x) < step)!.z;

    // somebody walking east has the front of the floor on the right
    for (const x of [5, 12, 20, 27])
      expect(depthAt(route(west, east)!, x) - depthAt(route(east, west)!, x)).toBeGreaterThan(0.3);
  });

  it('thirty_ways_fit_into_a_frame', () => {
    const asked = Array.from({ length: 30 }, (_, index) => pairs[(index * 211) % pairs.length]!);
    // taken in turns, so that a busy machine slows both alike
    const rounds = Array.from({ length: 30 }, () => ({
      reference: timed(referenceWork),
      ways: timed(() => asked.forEach(([from, to]) => route(from!, to!))),
    }));
    const quickest = (kind: 'reference' | 'ways') =>
      Math.min(...rounds.map((round) => round[kind]));

    // 12 ms on a desktop PC, where the reference takes 5.4 ms
    expect(quickest('ways') / quickest('reference')).toBeLessThan(1.7);
  });

  it('way_across_free_floor_makes_no_bow', () => {
    const place = (id: string) => places.find((one) => one.id === id)!;

    // media-4 to dev-12 is about 27 m round the double desks
    expect(route(place('media-4'), place('dev-12'))!.length).toBeLessThan(28);
    expect(route(place('dev-12'), place('media-4'))!.length).toBeLessThan(28);
  });

  it('somebody_looks_where_they_walk', () => {
    const astray = all.filter(({ points }) =>
      points.slice(1).some((point, i) => {
        const here = points[i]!;
        const heading = Math.atan2(point.x - here.x, point.z - here.z);
        return turn(here.yaw, heading) > 0.5;
      }),
    );

    expect(astray.map((one) => one.name)).toEqual([]);
  });

  it('search_cuts_no_blocked_corner', () => {
    const cut = pairs
      .filter((_, index) => index % 7 === 0)
      .filter(([from, to]) => {
        const path = search(cellAt(from!.x, from!.z), cellAt(to!.x, to!.z))!.map(cellCentre);
        return path
          .slice(1)
          .some((next, i) => !open(next.x, path[i]!.z) || !open(path[i]!.x, next.z));
      });

    expect(cut.map(([from, to]) => `${from!.id} to ${to!.id}`)).toEqual([]);
  });

  it('blocked_goal_gives_no_route', () => {
    expect(route({ x: 2, z: 8 }, { x: 10.5, z: 3.8 })).toBeNull();
    expect(route({ x: 10.5, z: 3.8 }, { x: 2, z: 8 })).toBeNull();
    expect(route({ x: 2, z: 8 }, { x: -1, z: 8 })).toBeNull();
  });
});
