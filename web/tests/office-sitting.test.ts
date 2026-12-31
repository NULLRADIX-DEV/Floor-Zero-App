import { describe, expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { Joint } from '../src/office/figure/pose';
import { lowestSole } from '../src/office/figure/sole';
import { standardLook } from '../src/office/figure/look';
import { seats } from '../src/office/floor/seats';
import { local } from '../src/office/floor/local';
import { pauseSpots } from '../src/office/floor/spots';
import { Body } from '../src/office/sim/body';
import { chairAt, pathAt, rollBack, SitValue } from '../src/office/sim/sitting';
import { legPoints, seatNamed, sitAndRise } from './support/sitRun';
import { person as base } from './support/officePeople';
import { frame, jumpWatch, office, standsIn, start } from './support/officeRun';

const person = (id: string, over = {}) => base(id, { since: start, ...over });
const searching = { activity: 'searching', since: start - 30_000 } as const;
const desk = seats.find((seat) => seat.id === 'backend')!;
const sofa = seats.find((seat) => seat.id === 'sofa-1')!;

const place = (seat: typeof desk, entry: number, value: number) => {
  const out = { x: 0, z: 0 };
  pathAt(out, seat, seat.entries[entry]!, value);
  return out;
};

describe('the way down to a seat', () => {
  test('it_starts_at_the_entry_and_ends_on_the_seat', () => {
    for (const seat of [desk, sofa]) {
      seat.entries.forEach((entry, index) => {
        expect(place(seat, index, 0).x).toBeCloseTo(entry.x, 6);
        expect(place(seat, index, 0).z).toBeCloseTo(entry.z, 6);
        expect(place(seat, index, 1).x).toBeCloseTo(seat.x, 6);
        expect(place(seat, index, 1).z).toBeCloseTo(seat.z, 6);
      });
    }
  });

  test('the_place_never_jumps', () => {
    for (let entry = 0; entry < desk.entries.length; entry += 1) {
      let last = place(desk, entry, 0);
      for (let value = frame / pace.sit; value <= 1; value += frame / pace.sit) {
        const next = place(desk, entry, value);
        expect(Math.hypot(next.x - last.x, next.z - last.z)).toBeLessThan(4 * frame);
        last = next;
      }
    }
  });

  test('the_chair_rolls_back_and_comes_back', () => {
    const rest = { x: desk.x, z: desk.z - 0.03, yaw: desk.yaw };
    const chair = { x: 0, z: 0, yaw: 0 };
    let furthest = 0;
    for (let value = 0; value <= 1; value += 0.01) {
      chairAt(chair, desk, rest, value);
      furthest = Math.max(furthest, rest.z - chair.z);
    }
    expect(furthest).toBeCloseTo(rollBack, 2);
    for (const value of [0, 1]) {
      chairAt(chair, desk, rest, value);
      expect(chair.z).toBeCloseTo(rest.z, 6);
    }
  });

  test('the_value_turns_round_with_momentum', () => {
    const value = new SitValue();
    let last = 0;
    let speed = 0;
    let largest = 0;
    for (let index = 0; index < 180; index += 1) {
      value.step(frame, index < 30 || index > 45);
      const next = (value.value - last) / frame;
      // at the ends the whole way is flat
      if (index > 0 && value.value > 0.01 && value.value < 0.99)
        largest = Math.max(largest, Math.abs(next - speed));
      speed = next;
      last = value.value;
    }
    expect(value.value).toBe(1);
    expect(largest).toBeLessThan(0.4);
  });
});

describe('sitting in the office', () => {
  test('sitting_down_can_turn_round_at_any_moment', () => {
    const coffee = pauseSpots.find((spot) => spot.id === 'coffee')!;
    const work = {
      ...coffee,
      ...desk,
      pose: 'type',
      seat: desk,
      label: '',
      pair: null,
    } as const;
    for (const moment of [0.1, 0.25, 0.4, 0.5, 0.65, 0.8, 0.95]) {
      const body = new Body('backend', standardLook('backend', 'backend'));
      const watch = jumpWatch([body]);
      let time = 0;
      const run = (seconds: number) => {
        for (let left = Math.round(seconds / frame); left > 0; left -= 1) {
          body.step((time += frame), frame, [body], null);
          watch.look();
        }
      };
      body.aim(coffee, 'reach');
      body.settle(0);
      body.aim(work, 'type');
      while (body.seated < moment && time < 60) run(frame);
      const height = body.pose[Joint.height]!;

      body.aim(coffee, 'reach');
      let lowest = height;
      for (let step = 0; step < 12; step += 1) {
        run(frame);
        lowest = Math.min(lowest, body.pose[Joint.height]!);
      }
      expect(body.seated).toBeLessThan(moment + 0.05);
      expect(lowest).toBeGreaterThan(height - 0.08);
      run(40);

      expect(body.seated).toBe(0);
      expect(body.spot?.id).toBe('coffee');
      expect(watch.largest.speed).toBeLessThan(4);
      expect(watch.largest.turn).toBeLessThan(12);
      expect(watch.largest.joint).toBeLessThan(4);
      expect(watch.largest.leg).toBeLessThan(18);
    }
  });

  test('no_shoe_goes_into_the_floor_on_the_way_down_or_up', () => {
    const coffee = pauseSpots.find((spot) => spot.id === 'coffee')!;
    for (const seat of [desk, sofa]) {
      const pose = seat === desk ? 'type' : 'sofa';
      const body = new Body('backend', standardLook('backend', 'backend'));
      let time = 0;
      let lowest = 0;
      const run = (seconds: number) => {
        for (let left = Math.round(seconds / frame); left > 0; left -= 1) {
          body.step((time += frame), frame, [body], null);
          if (body.seated > 0) lowest = Math.min(lowest, body.y + lowestSole(body.pose));
        }
      };
      body.aim(coffee, 'reach');
      body.settle(0);
      body.aim({ ...coffee, ...seat, pose, seat }, pose);
      run(40);
      expect(body.seated).toBe(1);
      body.aim(coffee, 'reach');
      run(5);
      expect(body.seated).toBe(0);
      expect(lowest).toBeGreaterThan(-0.01);
    }
  });

  test('chair_comes_back_to_its_place', () => {
    const room = office();
    room.set(person('backend'), person('tester', { activity: 'free' }));
    const home = room.sim.chairs.map((chair) => ({ ...chair }));
    let furthest = 0;
    const chair = room.sim.chairs.find((one) => one.id === 'backend')!;
    const rest = chair.z;

    room.set(person('backend', searching), person('tester', { activity: 'free' }));
    room.run(30, () => (furthest = Math.max(furthest, rest - chair.z)));
    expect(furthest).toBeGreaterThan(0.3);
    expect(room.sim.chairs).toEqual(home);

    room.set(person('backend'), person('tester', { activity: 'free' }));
    room.run(30);
    expect(room.sim.chairs).toEqual(home);
  });

  test('body_never_stands_in_the_desk', () => {
    const room = office();
    const people = ['backend', 'devops', 'tester', 'cto'].map((id) => person(id));
    room.set(...people);
    const caught: string[] = [];
    const look = () => {
      for (const figure of room.sim.figures) {
        if (figure.seated === 1) continue;
        const piece = standsIn(figure);
        if (piece === 'desk' || piece === 'planningTable') caught.push(`${figure.id} in ${piece}`);
      }
    };
    for (const activity of ['planning', 'writing', 'searching', 'writing'] as const) {
      room.set(
        ...people.map((one) => ({
          ...one,
          activity,
          since: room.now - 30_000,
        })),
      );
      room.run(30, look);
    }
    expect(caught).toEqual([]);
  });
});

const shin = 0.045;

describe('the legs on the way down and up', () => {
  test('the_upper_body_leans_forward_on_the_way_down', () => {
    let furthest = 0;
    sitAndRise(seatNamed('backend'), (body) => {
      if (body.seated > 0 && body.seated < 1) furthest = Math.max(furthest, body.pose[Joint.lean]!);
    });
    expect(furthest).toBeGreaterThan(0.25);
  });

  test('shins_keep_out_of_seat_and_sofa', () => {
    for (const id of ['backend', 'planning-3', 'planning-1', 'sofa-1']) {
      const seat = seatNamed(id);
      const chair = { x: 0, z: 0, yaw: 0 };
      let deepest = 0;
      sitAndRise(seat, (body) => {
        if (body.seated === 0 || body.seated === 1) return;
        if (seat.chair)
          chairAt(chair, seat, { ...local(seat, 0, -0.03), yaw: seat.yaw }, body.seated);
        // the middle of the seat: a chair moves, the sofa stands
        const middle = seat.chair ? local(chair, 0, 0.01) : local(seat, 0, -0.15);
        const [halfAcross, halfAlong, top, bottom] = seat.chair
          ? [0.24, 0.23, 0.485, 0.41]
          : [0.8, 0.43, 0.46, 0];
        for (const point of legPoints(body).shins.flat()) {
          const u = point.x - middle.x;
          const v = point.z - middle.z;
          const across = Math.abs(u * Math.cos(seat.yaw) - v * Math.sin(seat.yaw));
          const ahead = Math.abs(u * Math.sin(seat.yaw) + v * Math.cos(seat.yaw));
          const inside = Math.min(
            halfAcross + shin - across,
            halfAlong + shin - ahead,
            top + shin - point.y,
            point.y - (bottom - shin),
          );
          deepest = Math.max(deepest, inside);
        }
      });
      expect(deepest, id).toBeLessThan(0.025);
    }
  });
});
