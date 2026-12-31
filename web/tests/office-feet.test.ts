import { describe, expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { standardLook } from '../src/office/figure/look';
import { Joint, poseSize } from '../src/office/figure/pose';
import { poses } from '../src/office/figure/poses';
import { scaleOf } from '../src/office/figure/skeleton';
import { reachSole, soleAt, soleOf } from '../src/office/figure/sole';
import { pauseSpots } from '../src/office/floor/spots';
import { Body } from '../src/office/sim/body';
import { frame } from './support/officeRun';
import { seatNamed, seatSpot, sitAndRise } from './support/sitRun';
import {
  apart,
  driven,
  jolt,
  least,
  legJump,
  look,
  lowestPelvis,
  lowestShoe,
  seated,
  slid,
  swingHeight,
  walked,
  width,
  type Look,
} from './support/steps';

const coffee = pauseSpots.find((spot) => spot.id === 'coffee')!;

const turned = (degrees: number) => {
  const angle = (degrees * Math.PI) / 180;
  // so slow that nobody leaves the place
  return driven([[1.5, 0.001 * Math.sin(angle), 0.001 * Math.cos(angle)]]);
};

const corner = (run: boolean) =>
  driven([
    [2, 1, 0, run],
    [1.2, 0, 1, run],
    [1.5, 0, 0],
  ]);

const seatsSeen = [
  'backend',
  'planning-2',
  'planning-3',
  'planning-1',
  'sofa-1',
  'sofa-2',
  'cto',
].map((id) => [id, seated(seatNamed(id))] as const);

const waysSeen = (
  [
    ['coffee', 'punching-bag'],
    ['archive-shelf-1', 'bar-2'],
    ['stretch', 'bar-1'],
    ['stretch', 'table-tennis-1'],
    ['planning-1', 'sofa-2'],
    ['archive-shelf-4', 'arcade'],
    ['coffee', 'table-tennis-2'],
    ['planning-6', 'stretch'],
  ] as const
).map(([from, to]) => [`${from} to ${to}`, walked(from, to)] as const);

test('a_leg_reaches_the_sole_it_is_given', () => {
  const pose = new Float32Array(poseSize);
  const want = { x: 0.2, y: 0.03, z: 0.25, yaw: 0.5, pitch: 0.4 };
  const got = soleAt();
  poses.stand(pose, 0, 1);
  pose[Joint.height] = -0.1;
  reachSole(pose, 0, want);
  soleOf(pose, 0, got);
  for (const part of ['x', 'y', 'z', 'yaw', 'pitch'] as const)
    expect(got[part], part).toBeCloseTo(want[part], 2);
});

test('a_knee_never_snaps_straight', () => {
  const pose = new Float32Array(poseSize);
  poses.stand(pose, 0, 1);
  let last = Infinity;
  for (let ahead = 0; ahead < 0.8; ahead += 0.005) {
    reachSole(pose, 0, { x: 0.137, y: 0, z: ahead, yaw: 0, pitch: 0 });
    expect(pose[Joint.kneeLeft]).toBeGreaterThan(0.09);
    expect(pose[Joint.kneeLeft]).toBeLessThanOrEqual(last + 1e-6);
    last = pose[Joint.kneeLeft]!;
  }
});

describe('running and walking round corners', () => {
  test('a_leg_does_not_flip_while_running', () => {
    const seen = driven([[3, 1, 0, true]]);
    expect(legJump(seen)).toBeLessThan(18);
    expect(Math.max(...seen.map((one) => one.twist))).toBeLessThan(1.5);
  });

  test('the_pelvis_stays_up_in_a_curve', () => {
    for (const run of [false, true])
      expect(lowestPelvis(corner(run)), `run ${run}`).toBeGreaterThan(0.78);
  });

  test('a_leg_is_not_twisted_far_when_somebody_turns_back', () => {
    const seen = driven([
      [1, 1, 0],
      [1.5, -1, 0],
    ]);
    expect(Math.max(...seen.map((one) => one.twist))).toBeLessThan(0.95);
  });

  test('a_knee_does_not_jerk_when_the_feet_change_their_leader', () => {
    for (const run of [false, true]) {
      expect(jolt(corner(run), 'knees'), `run ${run}`).toBeLessThan(0.045);
      expect(legJump(corner(run)), `run ${run}`).toBeLessThan(18);
    }
  });
});

test('a_turn_starts_with_the_foot_on_its_side', () => {
  for (const degrees of [45, 60, 90, 120, 150]) {
    const first = (way: number) => turned(way).find(({ carried }) => carried.includes(false))!;
    expect(first(degrees).carried, `${degrees} to the left`).toEqual([false, true]);
    expect(first(-degrees).carried, `${degrees} to the right`).toEqual([true, false]);
  }
});

test('nobody_turns_faster_than_his_feet_can_follow', () => {
  const seen = turned(180);
  const fastest = seen.slice(1).map((one, index) => Math.abs(one.yaw - seen[index]!.yaw) / frame);
  expect(Math.max(...fastest)).toBeLessThan(pace.turnMost + 0.01);
});

describe('shoes keep apart', () => {
  test('turning_on_the_spot', () => {
    for (const degrees of [60, 90, 120, 150, 180, -60, -90, -120, -150])
      expect(least(turned(degrees), apart), `${degrees}`).toBeGreaterThan(0.06);
  });

  test('turning_back_while_walking', () => {
    for (const run of [false, true])
      for (const degrees of [165, 180, 195])
        for (let frames = 60; frames <= 120; frames += 8) {
          const angle = (degrees * Math.PI) / 180;
          const seen = driven([
            [frames / 60, 1, 0, run],
            [1.1, Math.cos(angle), Math.sin(angle), run],
            [0.7, 0, 0],
          ]);
          const name = `${run ? 'runs' : 'walks'} ${frames} frames and turns ${degrees}`;
          expect(least(seen, apart), name).toBeGreaterThan(0.06);
          expect(jolt(seen, 'knees'), name).toBeLessThan(0.045);
        }
  });

  test('at_seats_and_on_ways', () => {
    for (const [name, seen] of [...seatsSeen, ...waysSeen])
      expect(least(seen, apart), name).toBeGreaterThan(0.07);
  });

  test('no_leg_crosses_the_other_on_a_way', () => {
    for (const [name, seen] of waysSeen) expect(least(seen, width), name).toBeGreaterThan(0.02);
  });
});

test('a_leg_does_not_shoot_out_while_getting_up_at_the_desk', () => {
  const [, seen] = seatsSeen.find(([id]) => id === 'backend')!;
  const reach = seen
    .filter((one) => one.seated > 0.6 && one.seated < 1)
    .flatMap(({ heels, pelvis }) =>
      heels.map((heel) => Math.hypot(heel[0] - pelvis[0], heel[2] - pelvis[2])),
    );
  expect(Math.max(...reach)).toBeLessThan(0.56);
});

test('the_standing_shoe_stays_while_sitting_down_and_getting_up', () => {
  for (const [name, seen] of seatsSeen) {
    const sits = seen.findIndex((one) => one.seated === 1);
    const moves = (part: typeof seen) => part.filter((one) => one.seated > 0 && one.seated < 1);
    expect(slid(moves(seen.slice(0, sits))), `${name} down`).toBeLessThan(0.03);
    expect(slid(moves(seen.slice(sits))), `${name} up`).toBeLessThan(0.03);
  }
});

test('the_standing_shoe_stays_against_furniture', () => {
  for (const z of [1, -1]) {
    const seen = driven([
      [2.5, 0, z],
      [1.5, 0, 0],
    ]);
    expect(slid(seen), `towards ${z}`).toBeLessThan(0.05);
  }
});

test('the_standing_shoe_stays_while_somebody_turns_slowly_after_a_partner', () => {
  const [listens, talks] = ['backend', 'frontend'].map(
    (id) => new Body(id, standardLook(id, 'backend')),
  ) as [Body, Body];
  listens.aim(coffee, 'talk');
  listens.settle(0);
  listens.partner = talks;
  const seen: Look[] = [];
  for (let step = 1; step < 900; step += 1) {
    const angle = coffee.yaw + step * 0.002;
    const beside = { x: coffee.x + Math.sin(angle), z: coffee.z + Math.cos(angle) };
    talks.aim({ ...coffee, ...beside, id: 'beside' }, 'talk');
    talks.settle(0);
    listens.step(step * frame, frame, [], null);
    seen.push(look(listens));
  }
  expect(Math.abs(seen.at(-1)!.yaw - seen[0]!.yaw)).toBeGreaterThan(1);
  expect(slid(seen)).toBeLessThan(0.03);
});

test('a_foot_that_the_gait_lets_go_of_keeps_its_speed', () => {
  const seen = driven([
    [2.5, 0.3, 1],
    [1, 0, 0],
  ]);
  expect(jolt(seen, 'heels')).toBeLessThan(0.045);
});

test('a_knee_does_not_jerk_when_he_runs_into_furniture', () => {
  for (const from of [
    { x: 10, z: 8 },
    { x: 14, z: 12 },
    { x: 16, z: 16 },
  ])
    for (const [x, z] of [
      [0, 1],
      [1, 0],
      [0.7, 0.7],
      [-0.7, 0.7],
      [0.7, -0.7],
    ] as const) {
      const seen = driven([[2.5, x, z, true]], from);
      expect(jolt(seen, 'knees'), `${from.x} ${from.z} towards ${x} ${z}`).toBeLessThan(0.05);
    }
});

test('nobody_shoots_off_where_the_furniture_ends', () => {
  const seen = driven(
    [
      [1.9, 0, 1, true],
      [1, 1, 1, true],
    ],
    { x: 16, z: 16 },
  );
  const gains = seen.slice(1).map((one, index) => one.speed - seen[index]!.speed);
  expect(Math.max(...gains)).toBeLessThan(0.8);
});

describe('a stroll straight ahead', () => {
  const stroll = (id: string) =>
    driven(
      [
        [3, 1, 0],
        [1, 0, 0],
      ],
      undefined,
      id,
    );
  const seen = stroll('ceo');

  test('the_standing_shoe_stays_whatever_the_size', () => {
    for (const id of ['c', 'f', 'm']) {
      expect(Math.abs(scaleOf(id) - 1), id).toBeGreaterThan(0.024);
      expect(slid(stroll(id).slice(60, 180)), id).toBeLessThan(0.008);
    }
  });

  test('the_heel_comes_up_behind_the_body', () => {
    const heels = seen.flatMap(({ carried, heels, toes }) =>
      heels.map((heel, leg) => (carried[leg] ? heel[1] - toes[leg]![1] : 0)),
    );
    expect(Math.max(...heels)).toBeGreaterThan(0.1);
  });

  test('a_foot_keeps_its_speed_when_the_gait_takes_it_and_when_it_lands', () => {
    expect(jolt(seen, 'knees')).toBeLessThan(0.025);
  });

  test('the_swinging_foot_keeps_over_the_floor', () => {
    expect(swingHeight(seen)).toBeGreaterThan(0.008);
  });
});

test('no_shoe_goes_into_the_floor_when_it_lands', () => {
  for (const run of [false, true])
    expect(lowestShoe(corner(run)), `run ${run}`).toBeGreaterThan(-0.008);
});

test('the_gait_waits_until_its_feet_are_where_the_shoes_are', () => {
  for (const [from, to] of [
    ['coffee', 'punching-bag'],
    ['stretch', 'bar-1'],
  ] as const)
    expect(swingHeight(walked(from, to)), `${from} to ${to}`).toBeGreaterThan(0.01);
});

test('somebody_put_in_place_has_no_step_left', () => {
  const time = 5;
  const placed = (body: Body) => {
    body.aim(coffee, 'stand');
    body.settle(time);
    body.step(time + frame, frame, [], null);
    return Array.from(body.pose);
  };
  const walker = new Body('backend', standardLook('backend', 'backend'));
  walker.aim(seatSpot(seatNamed('backend')), 'type');
  walker.settle(0);
  walker.aim(coffee, 'stand');
  let steps = 0;
  while (steps < 120 || !walker.feet.stepping) walker.step((steps += 1) * frame, frame, [], null);

  const fresh = new Body('backend', standardLook('backend', 'backend'));
  expect(placed(walker)).toEqual(placed(fresh));
});

test('one_foot_stands_whenever_the_other_one_steps_at_a_seat', () => {
  sitAndRise(seatNamed('backend'), (body) => {
    if (body.seated > 0 && body.seated < 1)
      expect(body.feet.carries(0) || body.feet.carries(1)).toBe(true);
  });
});
