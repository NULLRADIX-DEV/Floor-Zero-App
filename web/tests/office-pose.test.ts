import { expect, test } from 'vitest';
import { Blend } from '../src/office/figure/blend';
import { lowestSole } from '../src/office/figure/sole';
import { eachTurn, Joint, poseSize } from '../src/office/figure/pose';
import type { Pose, PoseId } from '../src/office/figure/poseId';
import { poses } from '../src/office/figure/poses';
import { bones, scaleOf } from '../src/office/figure/skeleton';
import { poseAt, posed } from './support/figurePoints';
import { jointRun } from './support/jointRun';
import { mockupPoses, seed as mockupSeed, times } from './support/mockupPoses';

const ids = Object.keys(poses) as PoseId[];
const joints = Object.values(Joint);
const armJoints = [Joint.armLeftPitch, Joint.elbowLeft, Joint.armRightPitch, Joint.elbowRight];
const seeds = [0, 0.3, 1.37, 7.5, 41.1];

test('bones_hang_on_their_parent', () => {
  expect(bones.map((bone) => `${bone.name}<${bones[bone.parent]?.name ?? ''}`)).toEqual([
    'pelvis<',
    'chest<pelvis',
    'head<chest',
    'armLeft<chest',
    'foreLeft<armLeft',
    'armRight<chest',
    'foreRight<armRight',
    'thighLeft<pelvis',
    'shinLeft<thighLeft',
    'thighRight<pelvis',
    'shinRight<thighRight',
    'footLeft<shinLeft',
    'footRight<shinRight',
  ]);
  expect(bones[0]).toMatchObject({ x: 0, y: 0.93, z: 0 });
  expect(bones[3]).toMatchObject({ x: 0.168, y: 0.312, z: 0 });
  expect(bones[5]).toMatchObject({ x: -0.168, y: 0.312, z: 0 });
});

test('scale_is_seeded_and_small', () => {
  const scales = Array.from({ length: 200 }, (_, index) => scaleOf(`p${index}`));

  expect(scaleOf('p7')).toBe(scales[7]);
  expect(Math.min(...scales)).toBeGreaterThanOrEqual(0.972);
  expect(Math.max(...scales)).toBeLessThanOrEqual(1.028);
  expect(Math.max(...scales) - Math.min(...scales)).toBeGreaterThan(0.04);
});

test('every_value_of_a_pose_has_one_name', () => {
  expect(joints).toEqual(Array.from({ length: poseSize }, (_, index) => index));
});

test('a_pose_turns_every_bone_once', () => {
  const pose = Float32Array.from({ length: poseSize }, (_, index) => index + 1);
  const turned: number[][] = [];

  eachTurn(pose, (bone, x, y, z) => turned.push([bone, x, y, z]));

  expect(turned).toEqual([
    [0, 0, 0, 18],
    [1, 2, 3, 0],
    [2, 4, 5, 0],
    [3, 6, 8, 7],
    [4, 9, 0, 0],
    [5, 10, 12, 11],
    [6, 13, 0, 0],
    [7, 14, 21, 19 + 20],
    [8, 15, 0, 0],
    [9, 16, 22, -19 + 20],
    [10, 17, 0, 0],
    [11, 23, 25, 27],
    [12, 24, 26, 28],
  ]);
});

test('every_pose_exists', () => {
  expect([...ids].sort()).toEqual(
    (
      'box cheer cheerSeated dance draw hand hold lean pingPong play reach read rest search ' +
      'slump slumpStanding sofa stand stretch talk talkSeated think type watch wave'
    ).split(' '),
  );
  for (const id of ids) {
    const out = new Float32Array(poseSize).fill(NaN);
    poses[id](out, 3.7, 1.37);
    expect(out.every(Number.isFinite), id).toBe(true);
  }
});

test('every_pose_is_smooth_in_time', () => {
  const step = 1 / 240;
  for (const id of ids) {
    const limit = id === 'box' || id === 'dance' ? 40 : 20;
    let fastest = 0;
    for (const seed of seeds) {
      let before = poseAt(poses[id], 0, seed);
      for (let time = step; time < 60; time += step) {
        const now = poseAt(poses[id], time, seed);
        for (const joint of joints)
          fastest = Math.max(fastest, Math.abs(now[joint]! - before[joint]!) / step);
        before = now;
      }
    }
    expect(fastest, id).toBeLessThanOrEqual(limit);
  }
}, 30_000);

test('poses_of_the_mockup_are_unchanged', () => {
  for (const [id, values] of Object.entries(mockupPoses))
    times.forEach((time, index) => {
      const pose = poseAt(poses[id as PoseId], time, mockupSeed);
      const off = joints.map((joint) =>
        Math.abs(pose[joint]! - ((values[index] as readonly number[])[joint] ?? 0)),
      );
      expect(Math.max(...off), `${id} at ${time}`).toBeLessThan(0.0002);
    });
});

test('raised_hand_is_above_the_head', () => {
  for (const seed of seeds)
    for (let time = 0; time < 30; time += 0.1) {
      const point = posed(poseAt(poses.hand, time, seed));
      expect(point('foreRight', 0, -0.255).y).toBeGreaterThan(point('head', 0, 0.31).y + 0.07);
    }
});

test('elbow_and_knee_bend_the_right_way', () => {
  for (const id of ids)
    for (const seed of seeds)
      for (let time = 0; time < 30; time += 0.05) {
        const pose = poseAt(poses[id], time, seed);
        const elbows = [pose[Joint.elbowLeft]!, pose[Joint.elbowRight]!];
        const knees = [pose[Joint.kneeLeft]!, pose[Joint.kneeRight]!];
        expect(Math.max(...elbows), id).toBeLessThanOrEqual(0.001);
        expect(Math.min(...elbows), id).toBeGreaterThan(-2.6);
        expect(Math.min(...knees), id).toBeGreaterThanOrEqual(-0.001);
        expect(Math.max(...knees), id).toBeLessThan(2.2);
      }
}, 30_000);

test('change_keeps_place_and_speed', () => {
  let worst = 0;
  let found = '';
  for (const from of ids)
    for (const to of ids)
      for (let moment = 0; moment < 20; moment += 1) {
        const run = jointRun(new Blend(from, 1.37), 3 + moment * 1.37);
        run.steps(3);
        run.blend.change(to);
        run.steps(24);
        if (run.jump > worst) [worst, found] = [run.jump, `${from} to ${to}`];
      }
  expect(worst, found).toBeLessThanOrEqual(4);
}, 60_000);

test('change_in_the_middle_of_a_change_does_not_jump', () => {
  for (const gap of [1, 4, 9]) {
    const run = jointRun(new Blend('type', 1.37), 12);
    run.steps(3);
    for (const to of ['stretch', 'slump', 'hand', 'box', 'rest', 'stand'] as const) {
      run.blend.change(to);
      expect(run.blend.shown).toBe(to);
      run.steps(gap);
    }
    expect(run.jump).toBeLessThanOrEqual(4);
  }
});

test('blend_ends_exactly_in_the_new_pose', () => {
  const run = jointRun(new Blend('stretch', 1.37), 5);
  run.blend.change('think');
  run.steps(360);

  expect(run.blend.pose).toEqual(poseAt(poses.think, 11, 1.37));
});

test('result_does_not_depend_on_the_frame_rate', () => {
  const changes: readonly PoseId[] = ['hand', 'cheerSeated', 'type', 'box', 'slump', 'stand'];
  const at = (rate: number) => {
    const run = jointRun(new Blend('rest', 1.37), 2, rate);
    return changes.flatMap((to) => {
      run.blend.change(to);
      return [2, 3].map((fifteenths) => {
        run.steps((fifteenths * rate) / 15);
        return Float32Array.from(run.blend.pose);
      });
    });
  };
  const slow = at(30);
  const fast = at(165);

  slow.forEach((pose, index) => {
    const off = joints.map((joint) => Math.abs(pose[joint]! - fast[index]![joint]!));
    expect(Math.max(...off)).toBeLessThan(0.002);
  });
});

test('cheer_counts_from_the_change', () => {
  const arms = (start: number) => {
    const run = jointRun(new Blend('rest', 1.37), start);
    run.blend.change('cheerSeated');
    return Array.from({ length: 24 }, () => {
      run.steps(6);
      return armJoints.map((joint) => run.blend.pose[joint]!.toFixed(3));
    });
  };

  expect(arms(500)).toEqual(arms(10));
});

test('cheer_throws_both_arms_up_twice_and_opens', () => {
  for (const id of ['cheer', 'cheerSeated'] as const) {
    let highs = 0;
    let last = 0;
    let rising = false;
    for (let time = 0; time < 2.4; time += 0.01) {
      const up = posed(poseAt(poses[id], time, 0))('foreLeft', 0, -0.255).y;
      if (rising && up < last - 1e-4) highs += 1;
      if (Math.abs(up - last) > 1e-4) rising = up > last;
      last = up;
    }
    expect(highs, id).toBeGreaterThanOrEqual(2);

    const open = posed(poseAt(poses[id], 2.4, 0));
    const left = open('foreLeft', 0, -0.255);
    const right = open('foreRight', 0, -0.255);
    expect(left.x - right.x, id).toBeGreaterThan(0.9);
    expect(right.y, id).toBeGreaterThan(open('head').y);
  }
});

// the places of the approved desk and chair, in the frame of the seated figure
const tableTop = 0.743;
const tableEdge = 0.23;
const mouse = [-0.27, 0.77, 0.44] as const;
const palm = -0.262;

const sampled = Array.from({ length: 90 }, (_, index) => index * 0.21);
const pointsOf = (id: PoseId, time: number) => posed(poseAt(poses[id], time, 1.37));

test('bones_stand_in_their_places', () => {
  expect(bones.map((bone) => [bone.x, bone.y, bone.z])).toEqual([
    [0, 0.93, 0],
    [0, 0.13, 0],
    [0, 0.43, -0.005],
    [0.168, 0.312, 0],
    [0, -0.275, 0],
    [-0.168, 0.312, 0],
    [0, -0.275, 0],
    [0.092, -0.02, 0],
    [0, -0.425, 0],
    [-0.092, -0.02, 0],
    [0, -0.425, 0],
    [0, -0.4, 0],
    [0, -0.4, 0],
  ]);
});

test('reader_holds_the_mouse_and_follows_the_lines', () => {
  const turns = sampled.map((time) => poseAt(poses.read, time, 1.37)[Joint.headTurn]!);
  for (const time of sampled) {
    const hand = pointsOf('read', time)('foreRight', 0, palm);
    expect(Math.hypot(hand.x - mouse[0], hand.y - mouse[1], hand.z - mouse[2])).toBeLessThan(0.06);
  }
  expect(Math.max(...turns) - Math.min(...turns)).toBeGreaterThan(0.12);
});

test('leaning_back_the_hands_are_behind_the_head', () => {
  for (const time of sampled)
    for (const arm of ['foreLeft', 'foreRight']) {
      const point = pointsOf('lean', time);
      const hand = point(arm, 0, palm);
      const head = point('head', 0, 0.174);
      expect(hand.z).toBeLessThan(head.z - 0.04);
      expect(hand.distanceTo(head)).toBeGreaterThan(0.1);
      expect(hand.distanceTo(head)).toBeLessThan(0.17);
    }
});

test('slumped_forehead_lies_on_the_table', () => {
  for (const time of sampled) {
    const forehead = pointsOf('slump', time)('head', 0, 0.22, 0.105);
    expect(forehead.y).toBeGreaterThan(tableTop - 0.002);
    expect(forehead.y).toBeLessThan(tableTop + 0.035);
    expect(forehead.z).toBeGreaterThan(tableEdge);
  }
});

test('slumped_on_the_feet_head_and_shoulders_hang', () => {
  for (const time of sampled) {
    const point = pointsOf('slumpStanding', time);
    expect(point('head', 0, 0.174).z).toBeGreaterThan(0.17);
    expect(point('head', 0, 0.174).y).toBeLessThan(1.62);
  }
});

test('watcher_holds_the_chair_and_looks_at_the_screen', () => {
  // the watcher stands behind and beside the seat and faces its screen
  const yaw = Math.atan2(-0.35, 1.58);
  const fromSeat = (x: number, y: number, z: number) => {
    const [along, ahead] = [x - 0.35, z + 0.75];
    return {
      x: along * Math.cos(yaw) - ahead * Math.sin(yaw),
      y,
      z: along * Math.sin(yaw) + ahead * Math.cos(yaw),
    };
  };
  const edge = Array.from({ length: 39 }, (_, index) =>
    fromSeat(-0.19 + index * 0.01, 1.11, -0.333),
  );
  for (const time of sampled) {
    const point = pointsOf('watch', time);
    const hand = point('foreRight', 0, palm);
    expect(Math.min(...edge.map((at) => hand.distanceTo(at as never)))).toBeLessThan(0.07);
    const ahead = point('head', 0, 0.174, 1).sub(point('head', 0, 0.174));
    expect(Math.asin(-ahead.y)).toBeGreaterThan(0.25);
    expect(Math.asin(-ahead.y)).toBeLessThan(0.46);
  }
});

test('no_hand_of_a_seated_pose_is_in_the_table', () => {
  for (const id of ['talkSeated', 'read', 'hand', 'slump', 'cheerSeated', 'lean'] as const)
    for (const time of sampled)
      for (const arm of ['foreLeft', 'foreRight']) {
        const hand = pointsOf(id, time)(arm, 0, palm);
        if (hand.z > tableEdge) expect(hand.y, id).toBeGreaterThan(tableTop);
      }
});

test('seated_poses_sit', () => {
  const seated = ['talkSeated', 'read', 'hand', 'slump', 'cheerSeated', 'lean'] as const;
  for (const id of seated) {
    const pose = poseAt(poses[id], 1, 1.37);
    expect(pose[Joint.height], id).toBeCloseTo(-0.385, 6);
    expect(pose[Joint.kneeLeft], id).toBeGreaterThan(1);
    expect(pose[Joint.kneeRight], id).toBeGreaterThan(1);
  }
});

test('standing_poses_keep_their_soles_on_the_floor', () => {
  const standing = 'stand hold talk draw search reach wave watch cheer slumpStanding play'.split(
    ' ',
  );
  for (const id of standing as PoseId[]) {
    const places: number[] = [];
    for (let time = 0; time < 3; time += 0.02) {
      const pose = poseAt(poses[id], time, 1.37);
      expect(Math.abs(lowestSole(pose)), id).toBeLessThan(0.012);
      places.push(posed(pose)('shinLeft', 0, -0.482).z);
    }
    expect(Math.max(...places) - Math.min(...places), id).toBeLessThan(0.02);
  }
});

test('arms_of_a_feeling_are_not_mirrored', () => {
  for (const id of ['cheer', 'slump', 'slumpStanding', 'lean'] as const) {
    const off = sampled.map((time) => {
      const pose = poseAt(poses[id], time, 1.37);
      return Math.max(
        Math.abs(pose[Joint.armLeftPitch]! - pose[Joint.armRightPitch]!),
        Math.abs(pose[Joint.elbowLeft]! - pose[Joint.elbowRight]!),
        Math.abs(pose[Joint.armLeftRoll]! + pose[Joint.armRightRoll]!),
      );
    });
    expect(Math.max(...off), id).toBeGreaterThan(0.03);
  }
});

test('a_second_cheer_starts_again', () => {
  const run = jointRun(new Blend('rest', 1.37), 5);
  run.blend.change('cheerSeated');
  run.steps(150);
  const opened = run.blend.pose[Joint.elbowLeft]!;
  run.blend.change('cheerSeated', true);
  const elbows = Array.from({ length: 60 }, () => {
    run.steps(1);
    return run.blend.pose[Joint.elbowLeft]!;
  });

  expect(opened).toBeCloseTo(-0.25, 2);
  expect(Math.min(...elbows)).toBeLessThan(-0.9);
  expect(run.jump).toBeLessThanOrEqual(4);
});

test('a_cheer_begun_by_settling_starts_at_that_moment', () => {
  const blend = new Blend('rest', 1.37);
  blend.change('cheerSeated');
  blend.settle(500);

  expect(blend.pose[Joint.elbowLeft]).toBeCloseTo(-1.5, 2);
});

test('change_from_a_followed_source_that_has_moved_on_does_not_jump', () => {
  const source = { raised: 0 };
  const run = jointRun(new Blend('stand', 1.37), 5);
  run.blend.follow((out, time, seed) => {
    poses.stand(out, time, seed);
    out[Joint.armLeftPitch] = source.raised;
  });
  for (let index = 1; index <= 60; index += 1) {
    source.raised = -index / 60;
    run.steps(1);
  }
  source.raised = 2;
  run.blend.change('stand');
  run.steps(30);

  expect(run.jump).toBeLessThanOrEqual(4);
});
