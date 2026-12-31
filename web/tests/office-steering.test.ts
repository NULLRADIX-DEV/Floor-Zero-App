import { describe, expect, test } from 'vitest';
import { distanceTo, footprintsOf } from '../src/office/floor/footprints';
import { margin, open, openByHand } from '../src/office/floor/grid';
import { pieces } from '../src/office/floor/pieces';
import { roomAt, rooms } from '../src/office/floor/rooms';
import { seats } from '../src/office/floor/seats';
import { randomOf } from '../src/office/random';
import { Steering } from '../src/office/sim/ceo';
import { frame } from './support/officeRun';

const plants = pieces.filter((piece) => piece.kind === 'plant');

// metres from the middle of the nearest plant, measured in pot sizes
const nearPlant = ({ x, z }: { x: number; z: number }) =>
  Math.min(...plants.map((plant) => Math.hypot(plant.x - x, plant.z - z) / plant.size));

function walk(
  steering: Steering,
  at: { x: number; z: number },
  [x, z]: readonly [number, number],
  seconds: number,
  run = false,
  each: () => void = () => {},
) {
  steering.take({ x, z, run });
  for (let left = seconds; left > 1e-9; left -= frame) {
    steering.step(at, frame);
    each();
  }
}

describe('the ceo and the plants', () => {
  test('no_free_floor_lies_in_a_plant', () => {
    for (const plant of plants)
      for (let turn = 0; turn < 32; turn += 1) {
        const angle = (turn / 32) * 2 * Math.PI;
        for (let far = 0; far < 0.6 * plant.size; far += 0.05) {
          const x = plant.x + Math.sin(angle) * far;
          const z = plant.z + Math.cos(angle) * far;
          const stepped = openByHand({ x: 2, z: 8 }, { x, z });
          expect(stepped, `plant ${plant.x} ${plant.z} at ${x} ${z}`).toBe(false);
        }
      }
  });

  test('wild_steering_never_ends_in_a_plant', () => {
    const random = randomOf('plants');
    const steering = new Steering();
    const at = { x: 2, z: 8 };
    let nearest = Infinity;
    for (let turn = 0; turn < 600; turn += 1) {
      const angle = random() * 2 * Math.PI;
      const way = [Math.sin(angle), Math.cos(angle)] as const;
      walk(steering, at, way, 1.2, random() < 0.5, () => {
        nearest = Math.min(nearest, nearPlant(at));
      });
    }
    expect(nearest).toBeGreaterThan(0.6);
  });
});

describe('the ceo is never stuck', () => {
  test('after_pushing_into_the_wall_the_way_back_answers_at_once', () => {
    const steering = new Steering();
    const at = { x: 3, z: 0.6 };
    walk(steering, at, [0.6, -0.8], 3, true);
    const from = { ...at };
    walk(steering, at, [-0.8, 0.6], 0.5);
    expect(Math.hypot(at.x - from.x, at.z - from.z)).toBeGreaterThan(0.25);
  });

  test('he_slides_along_the_leaves_of_a_plant', () => {
    const steering = new Steering();
    const at = { x: 8.8, z: 10.2 };
    walk(steering, at, [0.8, 0.6], 3);
    expect(at.x).toBeGreaterThan(11.4);
  });
});

describe('the ceo and the furniture', () => {
  const solid = pieces.filter((piece) => piece.kind !== 'plant').flatMap(footprintsOf);
  const nearest = (at: { x: number; z: number }) =>
    Math.min(...solid.map((print) => distanceTo(print, at)));

  test('wild_pushing_never_stands_in_it', () => {
    const random = randomOf('furniture');
    const steering = new Steering();
    const at = { x: 2, z: 8 };
    let closest = Infinity;
    for (let turn = 0; turn < 600; turn += 1) {
      const angle = random() * 2 * Math.PI;
      walk(steering, at, [Math.sin(angle), Math.cos(angle)], 1.2, random() < 0.5, () => {
        closest = Math.min(closest, nearest(at));
      });
    }
    expect(closest).toBeGreaterThanOrEqual(margin - 1e-9);
  });
});

const eight = Array.from({ length: 8 }, (_, turn) => {
  return [Math.sin((turn / 4) * Math.PI), Math.cos((turn / 4) * Math.PI)] as const;
});

// whether some key moves somebody who stands there
const getsAway = (at: { x: number; z: number }) =>
  eight.some((way) => {
    const walker = { ...at };
    walk(new Steering(), walker, way, 0.2);
    return Math.hypot(walker.x - at.x, walker.z - at.z) > 0.01;
  });

test('somebody_among_the_leaves_steps_out', () => {
  let inside = 0;
  for (const plant of plants)
    for (const way of eight) {
      const at = { x: plant.x + way[0] * 0.4 * plant.size, z: plant.z + way[1] * 0.4 * plant.size };
      if (!open(at.x, at.z)) continue;
      inside += 1;
      expect(getsAway(at), `${at.x} ${at.z}`).toBe(true);
    }
  expect(inside).toBeGreaterThan(10);
});

test('nobody_is_ever_stuck', () => {
  const stuck: string[] = [];
  for (let x = 0.375; x < 34; x += 0.25)
    for (let z = 0.375; z < 30; z += 0.25) {
      if (!open(x, z)) continue;
      const to = ([dx, dz]: (typeof eight)[number]) => ({ x: x + dx / 50, z: z + dz / 50 });
      if (!eight.some((way) => openByHand({ x, z }, to(way)))) stuck.push(`${x} ${z}`);
    }
  expect(stuck).toEqual([]);
});

test('the_leaves_close_no_way_through_the_house', () => {
  const step = 0.25;
  const key = (x: number, z: number) => `${x},${z}`;
  const start = { x: 2.125, z: 8.125 };
  const reached = new Set([key(start.x, start.z)]);
  const queue = [start];
  for (const from of queue)
    for (const [dx, dz] of [
      [step, 0],
      [-step, 0],
      [0, step],
      [0, -step],
    ] as const) {
      const to = { x: from.x + dx, z: from.z + dz };
      if (reached.has(key(to.x, to.z)) || !openByHand(from, to)) continue;
      reached.add(key(to.x, to.z));
      queue.push(to);
    }
  for (const room of rooms) {
    const inside = queue.filter((at) => roomAt(at.x, at.z)?.id === room.id);
    expect(inside.length, room.id).toBeGreaterThan(20);
  }
  const lost = seats.filter((seat) =>
    seat.entries.every((entry) =>
      queue.every((at) => Math.hypot(at.x - entry.x, at.z - entry.z) > 0.5),
    ),
  );
  expect(lost.map((seat) => seat.id)).toEqual([]);
});
