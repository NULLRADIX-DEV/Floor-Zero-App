import { footprintsOf } from '../../src/office/floor/footprints';
import { pieces } from '../../src/office/floor/pieces';
import type { Route } from '../../src/office/floor/route';
import { seats } from '../../src/office/floor/seats';
import type { Point } from '../../src/office/floor/shapes';
import { archiveSpots, behind, pauseSpots, planningSpots } from '../../src/office/floor/spots';
import { distanceTo } from './officeGeometry';

// where ways begin and end: seat entries and places to stand
export const places: readonly (Point & { id: string })[] = [
  ...seats.map((seat) => ({ id: seat.id, ...seat.entries[0]! })),
  ...[...pauseSpots, ...archiveSpots, ...planningSpots].filter((spot) => !spot.seat),
  ...seats.filter((seat) => seat.chair).map(behind),
];

export const step = 0.05;

export function samples(way: Route) {
  const count = Math.max(1, Math.ceil(way.length / step));
  return Array.from({ length: count + 1 }, (_, index) => way.at((index * way.length) / count));
}

export const turn = (from: number, to: number): number =>
  Math.abs(Math.atan2(Math.sin(to - from), Math.cos(to - from)));

// footprints by the square metres near them
const near = 0.5;
const prints = new Map<number, ReturnType<typeof footprintsOf>[number][]>();
for (const print of pieces.flatMap(footprintsOf)) {
  const reach = Math.hypot(print.width, print.depth) / 2 + near;
  for (let x = Math.floor(print.x - reach); x <= print.x + reach; x += 1)
    for (let z = Math.floor(print.z - reach); z <= print.z + reach; z += 1) {
      const key = x * 100 + z;
      if (!prints.has(key)) prints.set(key, []);
      prints.get(key)!.push(print);
    }
}

// distance to the closest furniture, at most half a metre
export function clearanceAt(point: Point): number {
  let closest = near;
  for (const print of prints.get(Math.floor(point.x) * 100 + Math.floor(point.z)) ?? [])
    closest = Math.min(closest, distanceTo(print, point));
  return closest;
}
