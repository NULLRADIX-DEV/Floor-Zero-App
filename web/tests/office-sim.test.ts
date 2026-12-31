import { beforeAll, describe, expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { Joint } from '../src/office/figure/pose';
import { randomOf } from '../src/office/random';
import { Travel, wayTo } from '../src/office/sim/travel';
import type { Activity, OfficePerson } from '../src/office/state';
import { person as base } from './support/officePeople';
import { frame, jumpWatch, office, standsIn, start } from './support/officeRun';

type Office = ReturnType<typeof office>;

function walked(walk: Travel, seconds: number, seen: (speed: number) => void = () => {}) {
  for (let left = seconds; left > 0; left -= frame) {
    const [x, z] = [walk.x, walk.z];
    walk.step(frame, pace.walk);
    seen(Math.hypot(walk.x - x, walk.z - z) / frame);
  }
}

describe('walking', () => {
  test('a_way_is_walked_with_a_start_and_a_brake', () => {
    const walk = new Travel();
    walk.place(2, 8);
    walk.take(wayTo({ x: 2, z: 8 }, { x: 12, z: 8 }));
    const speeds: number[] = [];
    walked(walk, 12, (speed) => speeds.push(speed));

    expect(walk.walking).toBe(false);
    expect(walk.x).toBeCloseTo(12, 2);
    expect(walk.z).toBeCloseTo(8, 2);
    expect(Math.max(...speeds)).toBeLessThanOrEqual(pace.walk + 0.01);
    const jumps = speeds.slice(1).map((speed, index) => Math.abs(speed - speeds[index]!));
    expect(Math.max(...jumps)).toBeLessThan(0.15);
  });

  test('a_new_way_keeps_place_and_speed', () => {
    const walk = new Travel();
    walk.place(2, 8);
    walk.take(wayTo({ x: 2, z: 8 }, { x: 12, z: 8 }));
    walked(walk, 2);
    const [x, z] = [walk.x, walk.z];
    walk.step(frame, pace.walk);
    const before = { x: (walk.x - x) / frame, z: (walk.z - z) / frame };

    walk.take(wayTo(walk, { x: 2, z: 8 }));
    const [atX, atZ] = [walk.x, walk.z];
    walk.step(frame, pace.walk);

    expect(Math.hypot(walk.x - atX, walk.z - atZ)).toBeLessThan(pace.walk * frame * 1.5);
    expect((walk.x - atX) / frame).toBeCloseTo(before.x, 0);
    expect((walk.z - atZ) / frame).toBeCloseTo(before.z, 0);
  });

  test('a_way_shorter_than_the_brake_does_not_stop_dead', () => {
    const walk = new Travel();
    walk.place(2, 8);
    walk.take(wayTo({ x: 2, z: 8 }, { x: 12, z: 8 }));
    walked(walk, 2);
    walk.take(wayTo(walk, { x: walk.x + 0.1, z: 8 }));
    const speeds: number[] = [];
    walked(walk, 3, (speed) => speeds.push(speed));

    const jumps = speeds.slice(1).map((speed, index) => Math.abs(speed - speeds[index]!));
    expect(Math.max(...jumps)).toBeLessThan(0.25);
  });
});

const person = (id: string, over: Partial<OfficePerson> = {}) =>
  base(id, { since: start, ...over });
const searching = { activity: 'searching', since: start - 30_000 } as const;

const crew = (count: number) =>
  Array.from({ length: count }, (_, index) =>
    person(index < roles.length ? roles[index]! : `extra-${index}`),
  );
const roles = ['cto', 'dev-manager', 'allrounder', 'backend', 'devops', 'frontend', 'tester'];
const activities: readonly Activity[] = [
  'writing',
  'searching',
  'running',
  'talking',
  'thinking',
  'planning',
  'reviewing',
  'waiting',
  'free',
];

// random states every second, the same for the same seed
function wild(seed: string, seconds: number, count: number, each: (room: Office) => void) {
  const random = randomOf(seed);
  const room = office();
  let people = crew(count);
  room.set(...people);
  const pick = <T>(values: readonly T[]) => values[Math.floor(random() * values.length)]!;
  for (let second = 0; second < seconds; second += 1) {
    people = people.map((one) =>
      random() < 0.9
        ? one
        : {
            ...one,
            activity: pick(activities),
            hand: random() < 0.05,
            partner: pick(people).id,
            since: room.now - (random() < 0.5 ? 0 : 70_000),
          },
    );
    room.set(...people);
    if (random() < 0.5) room.sim.feel(pick(people).id, random() < 0.5);
    if (random() < 0.1) room.sim.say(pick(people).id, 'Fertig.');
    if (random() < 0.15)
      room.sim.steer(
        random() < 0.3 ? null : { x: random() - 0.5, z: random() - 0.5, run: random() < 0.3 },
      );
    if (random() < 0.03) room.sim.walkTo(random() * 34, random() * 30);
    if (random() < 0.05) room.sim.act(random() < 0.5 ? 'wave' : 'dance');
    if (random() < 0.05) room.sim.greet();
    room.run(1, () => each(room));
  }
}

describe('the office', () => {
  test('first_state_puts_everybody_in_place', () => {
    const room = office();
    room.set(person('backend'), person('tester', { activity: 'free' }), person('cto', searching));

    expect(room.figure('backend')).toMatchObject({
      seated: 1,
      speed: 0,
      x: 6.3,
    });
    expect(room.figure('backend').spot?.id).toBe('backend');
    expect(room.figure('tester').spot?.label).toBeDefined();
    expect(room.figure('cto').spot?.id).toMatch(/^archive-shelf/);
    expect(room.figure('ceo').spot?.id).toBe('ceo');
    expect(room.sim.figures).toHaveLength(4);
  });

  test('figure_walks_to_the_archive_and_back', () => {
    const room = office();
    room.set(person('backend'));
    const chair = () => room.sim.chairs.find((one) => one.id === 'backend')!;
    const home = { ...chair() };
    room.set(person('backend', searching));
    room.run(5);
    expect(room.figure('backend').speed).toBeGreaterThan(1);
    expect(room.figure('backend').spot).toBeNull();
    room.run(30);
    expect(room.figure('backend').spot?.id).toMatch(/^archive-shelf/);
    expect(room.figure('backend').seated).toBe(0);
    expect(chair()).toEqual(home);

    room.set(person('backend'));
    room.run(30);
    expect(room.figure('backend').spot?.id).toBe('backend');
    expect(room.figure('backend').seated).toBe(1);
  });

  test('new_goal_on_the_way_keeps_place_and_speed', () => {
    const room = office();
    room.set(person('backend'));
    room.set(person('backend', searching));
    room.run(6);
    const figure = room.figure('backend');
    const speed = figure.speed;
    const { x, z } = figure;

    room.set(person('backend', { hand: true }));
    room.run(frame);
    expect(Math.hypot(figure.x - x, figure.z - z)).toBeLessThan(speed * frame * 1.5);
    expect(figure.speed).toBeGreaterThan(speed * 0.6);
  });

  test('nobody_moves_faster_than_walking_allows', () => {
    const room = office();
    const people = crew(8);
    room.set(...people);
    const watch = jumpWatch(room.sim.figures);
    let walking = 0;
    const note = () => {
      watch.look();
      for (const figure of room.sim.figures)
        if (figure.seated === 0) walking = Math.max(walking, figure.speed);
    };
    for (const activity of ['searching', 'free', 'planning', 'writing'] as const) {
      room.set(
        ...people.map((one) => ({
          ...one,
          activity,
          since: room.now - 30_000,
        })),
      );
      room.run(25, note);
    }
    expect(watch.largest.speed).toBeLessThan(4);
    expect(walking).toBeGreaterThan(1.2);
    expect(walking).toBeLessThan(pace.walk + 0.1);
  });

  // the run is long, so it is walked once and both claims read from it
  describe('ten wild minutes with thirty people', () => {
    let watch: ReturnType<typeof jumpWatch> | null = null;
    const caught: string[] = [];
    let closest = Infinity;
    let frames = 0;

    beforeAll(() => {
      wild('wild', 600, 30, (room) => {
        watch ??= jumpWatch(room.sim.figures);
        watch.look();
        frames += 1;
        if (frames % 10) return;
        const resting = room.sim.figures.filter((figure) => figure.spot);
        resting.forEach((one, index) => {
          for (const other of resting.slice(index + 1))
            closest = Math.min(closest, Math.hypot(one.x - other.x, one.z - other.z));
        });
        if (frames % 20) return;
        for (const figure of resting) {
          const piece = standsIn(figure);
          if (piece) caught.push(`${figure.id} in ${piece} at ${figure.spot!.id}`);
        }
      });
    }, 60_000);

    test('ten_wild_minutes_without_a_jump', () => {
      const { speed, ceoSpeed, turn, rise, joint, leg } = watch!.largest;
      expect(frames).toBe(36_000);
      expect(speed).toBeLessThan(4);
      expect(ceoSpeed).toBeLessThan(6);
      expect(turn).toBeLessThan(12);
      expect(rise).toBeLessThan(0.2);
      expect(joint).toBeLessThan(4);
      expect(leg).toBeLessThan(18);
      expect(caught).toEqual([]);
    });

    test('two_people_never_rest_on_one_spot', () => {
      expect(closest).toBeGreaterThan(0.35);
    });
  });

  test('feeling_ends_by_itself', () => {
    const room = office();
    room.set(person('backend'));
    room.run(1);
    const lean = () => room.figure('backend').pose[Joint.lean]!;
    room.sim.feel('backend', false);
    room.run(1.5);
    expect(lean()).toBeGreaterThan(0.8);
    room.run(pace.slump);
    expect(lean()).toBeLessThan(0.2);
  });

  test('feeling_does_not_stop_the_work_below', () => {
    const room = office();
    room.set(person('backend'));
    room.set(person('backend', searching));
    room.sim.feel('backend', true);
    room.run(1.5);
    const figure = room.figure('backend');
    expect(figure.pose[Joint.armLeftPitch]!).toBeLessThan(-1.5);
    room.run(3);
    expect(figure.seated).toBeLessThan(1);
    room.run(30);
    expect(figure.spot?.id).toMatch(/^archive-shelf/);
  });

  test('sleeping_page_does_not_replay', () => {
    const room = office();
    room.set(person('backend'));
    room.set(person('backend', searching));
    room.sim.feel('backend', false);
    room.sim.step(60, start + 60_000);

    const figure = room.figure('backend');
    expect(figure.spot?.id).toMatch(/^archive-shelf/);
    expect(figure.speed).toBe(0);
    expect(figure.pose[Joint.lean]!).toBeLessThan(0.1);
  });

  test('motion_off_puts_everybody_in_place', () => {
    const room = office(false);
    room.set(person('backend'));
    room.set(person('backend', searching));
    room.sim.feel('backend', false);
    room.run(frame);

    const figure = room.figure('backend');
    expect(figure.spot?.id).toMatch(/^archive-shelf/);
    expect(figure.pose[Joint.lean]!).toBeLessThan(0.1);

    room.set(person('backend', { hand: true }));
    room.run(frame);
    expect(figure.seated).toBe(1);
    expect(figure.pose[Joint.armRightPitch]!).toBeLessThan(-2.5);
  });

  test('motion_off_is_still', () => {
    const room = office();
    room.set(person('backend'));
    room.run(1);
    expect(room.sim.still()).toBe(false);
    room.sim.setMotion(false);
    room.run(frame);
    expect(room.sim.still()).toBe(false);
    const time = room.sim.time;
    const pose = Array.from(room.figure('backend').pose);
    room.run(2);
    expect(room.sim.still()).toBe(true);
    expect(room.sim.time).toBe(time);
    expect(Array.from(room.figure('backend').pose)).toEqual(pose);

    room.set(person('backend', { hand: true }));
    room.run(frame);
    expect(room.sim.still()).toBe(false);
  });

  test('dark_desk_when_nobody_works', () => {
    const room = office();
    room.set(person('backend'), person('tester', { activity: 'free' }));
    expect([...room.sim.active].sort()).toEqual(['backend', 'ceo']);

    room.set(person('backend', searching), person('tester'));
    room.run(40);
    expect([...room.sim.active].sort()).toEqual(['ceo', 'tester']);
  });

  test('every_person_has_a_desk_even_while_away', () => {
    const room = office();
    room.set(person('backend', searching));
    expect(['backend', 'ceo', 'nobody'].map((id) => room.sim.deskOf(id))).toEqual([
      'backend',
      'ceo',
      null,
    ]);
  });

  test('counts_follow_what_people_do', () => {
    const room = office();
    room.set(
      person('backend'),
      person('tester', { activity: 'free' }),
      person('devops', { activity: 'waiting' }),
      person('cto', searching),
    );
    expect(room.sim.counts()).toEqual({
      working: 1,
      waiting: 1,
      archive: 1,
      pause: 1,
    });
  });

  test('people_come_and_go', () => {
    const room = office();
    room.set(person('backend'));
    room.set(person('backend'), person('tester'));
    expect(room.figure('tester')).toMatchObject({ seated: 1, awake: 0 });
    room.run(2);
    expect(room.figure('tester').awake).toBeCloseTo(1, 2);
    room.set(person('tester', { activity: 'free' }));
    expect(room.sim.figure('backend')).toBeNull();
    room.run(30);
    expect(room.figure('tester').awake).toBeCloseTo(0.62, 2);
  });

  test('speech_ends_by_itself', () => {
    const room = office();
    room.set(person('backend'));
    room.sim.say('backend', 'Fertig.');
    expect(room.figure('backend').speech).toBe('Fertig.');
    room.run(pace.speech + 0.1);
    expect(room.figure('backend').speech).toBe('');
  });

  test('the_two_at_the_table_swing_against_each_other', () => {
    const room = office();
    room.set(...crew(8).map((one) => ({ ...one, activity: 'free' as const })));
    const at = (spot: string) => room.sim.figures.find((figure) => figure.spot?.id === spot)!;
    const turn = (spot: string) => at(spot).pose[Joint.turn]!;
    expect(turn('table-tennis-1')).toBeCloseTo(0.3 * Math.sin(room.sim.time * 4.4), 6);
    expect(turn('table-tennis-2')).toBeCloseTo(-turn('table-tennis-1'), 6);
    room.run(1);
    expect(turn('table-tennis-1')).toBeCloseTo(0.3 * Math.sin(room.sim.time * 4.4), 2);
  });

  test('same_input_gives_the_same_office', () => {
    const seen: string[][] = [[], []];
    for (const run of seen) {
      let frames = 0;
      wild('same', 20, 12, (room) => {
        frames += 1;
        if (frames % 60) return;
        for (const { x, z, yaw, pose, seated } of room.sim.figures)
          run.push([x, z, yaw, seated, ...pose].join());
      });
    }
    expect(seen[1]).toEqual(seen[0]);
  });
});
