import { beforeAll, describe, expect, test, vi } from 'vitest';
import { Life } from '../bench/life';
import { pace } from '../src/motion/pace';
import { standardLook } from '../src/office/figure/look';
import type { Spot } from '../src/office/floor/shapes';
import { pauseSpots } from '../src/office/floor/spots';
import { randomOf } from '../src/office/random';
import { Body } from '../src/office/sim/body';
import { Steering } from '../src/office/sim/ceo';
import { Manners } from '../src/office/sim/crowd';
import { person } from './support/officePeople';
import { frame, office, standsIn } from './support/officeRun';
import { seatNamed, seatSpot } from './support/sitRun';

const apart = 0.45; // metres between two bodies, shoulders may almost touch

const coffee = pauseSpots.find((spot) => spot.id === 'coffee')!;
const at = (x: number, z: number): Spot => ({
  ...coffee,
  id: `at:${x}:${z}`,
  x,
  z,
  yaw: 0,
  pose: 'stand',
});

type Way = readonly [from: readonly [number, number], to: readonly [number, number]];

// bodies on their own, everything they do to each other is seen in every frame
function scene(ids: readonly string[], ways: readonly Way[]) {
  const bodies = ids.map((id) => new Body(id, standardLook(id, id)));
  const steering = new Steering();
  ways.forEach(([[x, z]], index) => {
    bodies[index]!.aim(at(x, z), 'stand');
    bodies[index]!.settle(0);
  });
  ways.forEach(([from, to], index) => {
    if (from !== to) bodies[index]!.aim(at(...to), 'stand');
  });
  let time = 0;
  const seen = { closest: Infinity, fastest: 0, jolt: 0, inFurniture: '' };
  const last = bodies.map(({ x, z }) => ({ x, z, speed: 0 }));
  return {
    bodies,
    steering,
    seen,
    run(seconds: number, each: () => void = () => {}) {
      for (let left = Math.round(seconds / frame); left > 0; left -= 1) {
        time += frame;
        for (const body of bodies)
          body.step(time, frame, bodies, body.id === 'ceo' ? steering : null);
        bodies.forEach((body, index) => {
          const before = last[index]!;
          const speed = Math.hypot(body.x - before.x, body.z - before.z) / frame;
          if (body.id !== 'ceo') {
            seen.fastest = Math.max(seen.fastest, speed);
            seen.jolt = Math.max(seen.jolt, Math.abs(speed - before.speed));
          }
          Object.assign(before, { x: body.x, z: body.z, speed });
          if (body.walking) seen.inFurniture ||= standsIn(body) ?? '';
          for (const other of bodies.slice(index + 1))
            if (!body.seatedDown || !other.seatedDown)
              seen.closest = Math.min(seen.closest, Math.hypot(body.x - other.x, body.z - other.z));
        });
        each();
      }
    },
    arrived: () =>
      ways.every(([, [x, z]], index) => {
        const body = bodies[index]!;
        return Math.hypot(body.x - x, body.z - z) < 0.05;
      }),
  };
}

// nothing that looks like a fright: no jump, no run, no furniture
function calm({ seen }: ReturnType<typeof scene>) {
  expect(seen.closest).toBeGreaterThanOrEqual(apart);
  expect(seen.fastest).toBeLessThan(pace.walk + 0.25);
  expect(seen.jolt).toBeLessThan(0.3);
  expect(seen.inFurniture).toBe('');
}

// how often somebody turns from one side of the straight way to the other
function sides() {
  let side = 0;
  let turns = 0;
  return (off: number) => {
    if (Math.abs(off) < 0.08) return turns;
    if (side !== 0 && Math.sign(off) !== side) turns += 1;
    side = Math.sign(off);
    return turns;
  };
}

describe('two people never share a place', () => {
  test('two_who_meet_in_a_corridor', () => {
    const room = scene(
      ['a', 'b'],
      [
        [
          [4, 8],
          [12, 8],
        ],
        [
          [12, 8],
          [4, 8],
        ],
      ],
    );
    const watch = [sides(), sides()];
    let turns = 0;
    room.run(10, () => {
      turns = Math.max(turns, ...room.bodies.map((body, index) => watch[index]!(body.z - 8)));
    });
    calm(room);
    expect(turns).toBe(0);
    expect(room.arrived()).toBe(true);
  });

  test('two_who_cross', () => {
    const room = scene(
      ['a', 'b'],
      [
        [
          [12, 8],
          [20, 8],
        ],
        [
          [16, 12],
          [16, 7.6],
        ],
      ],
    );
    room.run(14);
    calm(room);
    expect(room.arrived()).toBe(true);
  });

  test('three_in_a_corridor', () => {
    const room = scene(
      ['a', 'b', 'c'],
      [
        [
          [4, 8],
          [13, 8],
        ],
        [
          [13, 8.3],
          [4, 8.3],
        ],
        [
          [13, 7.7],
          [4.2, 7.7],
        ],
      ],
    );
    room.run(14);
    calm(room);
    expect(room.arrived()).toBe(true);
  });

  test('two_at_one_door', () => {
    const room = scene(
      ['a', 'b'],
      [
        [
          [5.2, 4.5],
          [5.2, 8.5],
        ],
        [
          [5.2, 8.5],
          [5.2, 4.5],
        ],
      ],
    );
    let waited = 0;
    room.run(12, () => {
      if (room.bodies.some((body) => body.walking && body.speed < 0.1)) waited += frame;
    });
    calm(room);
    expect(waited).toBeLessThan(3);
    expect(room.arrived()).toBe(true);
  });

  test('somebody_standing_is_passed', () => {
    const room = scene(
      ['a', 'b'],
      [
        [
          [4, 8],
          [13, 8],
        ],
        [
          [8, 8],
          [8, 8],
        ],
      ],
    );
    room.run(11);
    calm(room);
    expect(room.arrived()).toBe(true);
  });

  test('somebody_standing_in_a_narrow_place_is_walked_round', () => {
    // between the stools and the bar there is little floor left
    const room = scene(
      ['a', 'b'],
      [
        [
          [14, 27.6],
          [19, 25],
        ],
        [
          [17.2, 26.6],
          [17.2, 26.6],
        ],
      ],
    );
    room.run(14);
    calm(room);
    expect(room.arrived()).toBe(true);
  });

  test('whoever_leaves_a_chair_lets_somebody_pass_first', () => {
    const room = scene(
      ['a', 'b'],
      [
        [
          [5, 10.7],
          [5, 10.7],
        ],
        [
          [3, 10.6],
          [11, 10.6],
        ],
      ],
    );
    const [sitter] = room.bodies;
    const seat = seatNamed('backend');
    sitter!.aim(seatSpot(seat), 'type');
    sitter!.settle(0);
    room.run(1.2);
    sitter!.aim(at(10, 10), 'stand');
    room.run(12);
    expect(room.seen.closest).toBeGreaterThanOrEqual(apart);
    expect(sitter!.seated).toBe(0);
  });

  test('somebody_passes_the_ceo_who_stands_in_the_corridor', () => {
    const room = scene(
      ['ceo', 'b'],
      [
        [
          [8, 8],
          [8, 8],
        ],
        [
          [4, 8],
          [13, 8],
        ],
      ],
    );
    room.run(11);
    calm(room);
    expect(room.arrived()).toBe(true);
  });

  test('the_steered_ceo_goes_round_somebody_standing', () => {
    const room = scene(
      ['ceo', 'b'],
      [
        [
          [5, 8],
          [5, 8],
        ],
        [
          [8, 8],
          [8, 8],
        ],
      ],
    );
    const [ceo, standing] = room.bodies;
    ceo!.release(room.steering);
    room.steering.take({ x: 1, z: 0, run: false });
    room.run(4);
    expect(room.seen.closest).toBeGreaterThanOrEqual(apart);
    expect(ceo!.x).toBeGreaterThan(standing!.x + 1);
    expect([standing!.x, standing!.z]).toEqual([8, 8]);
  });

  test.each([false, true])('the_steered_ceo_and_somebody_coming_his_way_%s', (run) => {
    const room = scene(
      ['ceo', 'b'],
      [
        [
          [4, 8],
          [4, 8],
        ],
        [
          [13, 8],
          [4, 8.6],
        ],
      ],
    );
    const [ceo] = room.bodies;
    ceo!.release(room.steering);
    room.steering.take({ x: 1, z: 0, run });
    room.run(run ? 3 : 5);
    expect(room.seen.closest).toBeGreaterThanOrEqual(apart);
    expect(ceo!.x).toBeGreaterThan(9);
  });

  test('minding_thirty_walkers_fits_into_a_frame', () => {
    // two rows of fifteen who walk through each other
    const room = scene(
      Array.from({ length: 30 }, (_, index) => `p${index}`),
      Array.from({ length: 30 }, (_, index): Way => {
        const x = 3 + (index % 15) * 2;
        const [from, to] = index < 15 ? [7.6, 8.4] : [8.4, 7.6];
        return [
          [x, from],
          [34 - x, to],
        ];
      }),
    );
    const mind = Manners.prototype.mind;
    let spent = 0;
    const watch = vi.spyOn(Manners.prototype, 'mind').mockImplementation(function (
      this: Manners,
      ...given
    ) {
      const before = performance.now();
      mind.apply(this, given);
      spent += performance.now() - before;
    });
    let quickest = Infinity;
    for (let batch = 0; batch < 8; batch += 1) {
      spent = 0;
      room.run(0.25);
      quickest = Math.min(quickest, spent / 15);
    }
    watch.mockRestore();
    expect(quickest).toBeLessThan(0.3);
  });

  test('the_ceo_sent_to_where_somebody_stands_stops_beside_them', () => {
    const room = office();
    room.set(person('tester', { activity: 'free' }));
    const stander = room.figure('tester');
    expect(stander.seated).toBe(0);
    room.sim.walkTo(stander.x, stander.z);
    let closest = Infinity;
    const gap = () => {
      const ceo = room.figure('ceo');
      return Math.hypot(ceo.x - stander.x, ceo.z - stander.z);
    };
    room.run(30, () => (closest = Math.min(closest, gap())));
    expect(closest).toBeGreaterThanOrEqual(apart);
    expect(gap()).toBeLessThan(1);
  });
});

// ten minutes of the invented company of the bench, the same for the same seed
function company(seed: string, seconds: number, each: (room: ReturnType<typeof office>) => void) {
  const random = randomOf(seed);
  const room = office();
  const rolls = vi.spyOn(Math, 'random').mockImplementation(random);
  const clock = vi.spyOn(Date, 'now').mockImplementation(() => room.now);
  const life = new Life();
  room.sim.set(life.state);
  let next = 60;
  for (let step = 0; step < seconds * 60; step += 1) {
    if (step === next) {
      life.change();
      room.sim.set(life.state);
      next += 60 + Math.floor(random() * 240);
    }
    if (step % 1800 === 900) room.sim.walkTo(3 + random() * 26, 3 + random() * 22);
    room.run(frame);
    each(room);
  }
  rolls.mockRestore();
  clock.mockRestore();
}

describe.each(['one', 'two', 'three'])('ten minutes of the company, seed %s', (seed) => {
  let closest = Infinity;
  let meetings = 0; // frames in which two are too close
  let stuck = 0; // the longest anybody stands still on a way, in frames
  let frames = 0;
  const where: string[] = [];

  beforeAll(() => {
    const still = new Map<string, number>();
    company(seed, 600, (room) => {
      frames += 1;
      const all = room.sim.figures;
      all.forEach((one, index) => {
        const waits = one.walking && one.speed < 0.08 ? (still.get(one.id) ?? 0) + 1 : 0;
        still.set(one.id, waits);
        stuck = Math.max(stuck, waits);
        for (let next = index + 1; next < all.length; next += 1) {
          const other = all[next]!;
          const distance = Math.hypot(one.x - other.x, one.z - other.z);
          if (distance >= apart || (one.seatedDown && other.seatedDown)) continue;
          meetings += 1;
          closest = Math.min(closest, distance);
          if (distance < 0.3)
            where.push(`${frames}: ${one.id} ${other.id} ${one.x.toFixed(1)},${one.z.toFixed(1)}`);
        }
      });
    });
  }, 120_000);

  test('nobody_walks_through_anybody', () => {
    expect(frames).toBe(36_000);
    // in the narrowest places two who waited for each other may brush shoulders
    expect(meetings / 60, `closest ${closest}, first ${where[0]}`).toBeLessThan(2);
    expect(Math.min(closest, apart)).toBeGreaterThan(0.2);
  });

  test('nobody_is_stuck', () => {
    expect(stuck / 60).toBeLessThan(4);
  });
});
