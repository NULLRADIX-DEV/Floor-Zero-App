import { describe, expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { open, openByHand } from '../src/office/floor/grid';
import { Joint } from '../src/office/figure/pose';
import { randomOf } from '../src/office/random';
import { Steering } from '../src/office/sim/ceo';
import { person as base } from './support/officePeople';
import { frame, jumpWatch, office, standsIn, start } from './support/officeRun';

function steered(steering: Steering, at: { x: number; z: number }, seconds: number) {
  const speeds: number[] = [];
  for (let left = seconds; left > 0; left -= frame) {
    const { x, z } = at;
    steering.step(at, frame);
    expect(open(at.x, at.z)).toBe(true);
    speeds.push(Math.hypot(at.x - x, at.z - z) / frame);
  }
  return speeds;
}

const freePlaces = [
  { x: 10, z: 8 },
  { x: 14, z: 12 },
  { x: 16, z: 16 },
];
const ways = [
  [0, 1],
  [0, -1],
  [1, 0],
  [-1, 0],
] as const;

describe('steering the ceo', () => {
  test('he_starts_and_stops_softly_and_runs_faster', () => {
    const steering = new Steering();
    const at = { x: 2, z: 8 };
    steering.take({ x: 1, z: 0, run: false });
    const walking = steered(steering, at, 1);
    expect(walking[0]).toBeLessThan(0.1);
    expect(walking.at(-1)).toBeCloseTo(pace.stroll, 2);

    steering.take({ x: 1, z: 0, run: true });
    expect(steered(steering, at, 1.5).at(-1)).toBeCloseTo(pace.run, 2);

    steering.take(null);
    const resting = steered(steering, at, 2);
    expect(resting[0]).toBeGreaterThan(1);
    expect(resting.at(-1)).toBe(0);
    expect(steering.moving).toBe(false);
  });

  test('he_slides_along_furniture', () => {
    const steering = new Steering();
    const at = { x: 2, z: 8 };
    steering.take({ x: 0.7, z: 0.7, run: false });
    steered(steering, at, 4);
    expect(at.z).toBeLessThan(9);
    expect(at.x).toBeGreaterThan(5);
  });

  test('he_brakes_before_furniture_and_still_gets_to_it', () => {
    let arrived = 0;
    for (const from of freePlaces)
      for (const [x, z] of ways) {
        const steering = new Steering();
        const at = { ...from };
        steering.take({ x, z, run: true });
        const speeds = steered(steering, at, 4);
        const name = `${from.x} ${from.z} towards ${x} ${z}`;
        const losses = speeds.slice(1).map((speed, index) => speeds[index]! - speed);
        expect(Math.max(...losses), name).toBeLessThan(0.25);
        if (speeds.at(-1)! > 0) continue;
        arrived += 1;
        const near = { x: at.x + x * 0.05, z: at.z + z * 0.05 };
        expect(openByHand(at, near), name).toBe(false);
      }
    expect(arrived).toBeGreaterThan(5);
  });
});

const person = (id: string, over = {}) => base(id, { since: start, ...over });
const searching = { activity: 'searching', since: start - 30_000 } as const;

describe('the ceo in the office', () => {
  test('ceo_does_not_walk_through_furniture', () => {
    const room = office();
    room.set(person('backend'));
    const ceo = room.figure('ceo');
    const random = randomOf('ceo');
    const watch = jumpWatch(room.sim.figures);
    const caught: string[] = [];
    const look = () => {
      watch.look();
      if (ceo.seated > 0) return;
      const piece = standsIn(ceo);
      if (piece && piece !== 'chair') caught.push(piece);
    };
    for (let turn = 0; turn < 200; turn += 1) {
      room.sim.steer({ x: random() - 0.5, z: random() - 0.5, run: random() < 0.5 });
      room.run(1.5, look);
    }
    expect(caught).toEqual([]);
    expect(watch.largest.ceoSpeed).toBeLessThan(6);
  });

  test('ceo_sits_until_he_walks_and_walks_where_he_is_sent', () => {
    const room = office();
    room.set(person('backend'));
    const ceo = room.figure('ceo');
    room.run(5);
    expect(ceo.seated).toBe(1);

    room.sim.walkTo(10, 8);
    room.run(20);
    expect(ceo.seated).toBe(0);
    expect(ceo.x).toBeCloseTo(10, 1);
    expect(ceo.z).toBeCloseTo(8, 1);

    room.sim.walkTo(20, 8);
    room.run(2);
    room.sim.steer({ x: 0, z: 0.1, run: false });
    room.sim.steer(null);
    room.run(3);
    const { x } = ceo;
    room.run(3);
    expect(ceo.x).toBeCloseTo(x, 2);
    expect(x).toBeLessThan(18);
  });

  test('greeting_turns_both_to_each_other', () => {
    const room = office();
    room.set(person('tester', searching));
    const other = room.figure('tester');
    const ceo = room.figure('ceo');
    expect(room.sim.greet()).toBeNull();

    room.sim.walkTo(other.x - 1, other.z + 1.2);
    room.run(40);
    expect(room.sim.greet()).toBe('tester');
    room.run(2);
    const towards = (from: typeof ceo, to: typeof ceo) => {
      const look = from.yaw + from.pose[Joint.headTurn]!;
      const angle = Math.atan2(to.x - from.x, to.z - from.z) - look;
      return Math.abs(Math.atan2(Math.sin(angle), Math.cos(angle)));
    };
    expect(towards(ceo, other)).toBeLessThan(0.3);
    expect(towards(other, ceo)).toBeLessThan(0.3);
  });
});
