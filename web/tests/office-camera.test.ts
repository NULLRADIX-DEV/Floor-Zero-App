import { describe, expect, test } from 'vitest';
import { zoomBy } from '../src/office/camera/levels';
import { covers } from '../src/office/camera/pick';
import { OfficeCamera } from '../src/office/camera/camera';
import { spreads } from '../src/office/camera/shots';
import type { Place } from '../src/office/office';
import { pace } from '../src/motion/pace';
import { cameraAt, companyOf, figureAt, frame, Motion, run } from './support/officeCamera';

const room = (id: string): Place => ({ level: 'room', room: id });
const size = (camera: OfficeCamera) => camera.lens.distance * camera.lens.spread;

describe('new_goal_keeps_place_and_speed', () => {
  test('a_new_place_in_the_middle_of_a_move', () => {
    const camera = cameraAt();
    camera.go(room('ceo'));
    run(camera, 0.2);
    const before = { ...camera.lens };
    camera.go(room('pause'));
    camera.step(0, companyOf());
    expect(camera.lens).toEqual(before);

    const goals = ['', 'ceo', 'pause'].map((id) => {
      const still = cameraAt();
      if (id) still.go(room(id));
      still.settle();
      const { x, y, z, azimuth, polar } = still.lens;
      return [x, y, z, Math.log(size(still)), azimuth, polar];
    });
    const motion = new Motion(camera);
    motion.watch(120);
    // a spring turns with rate squared times the change of the goal, no harder
    motion.kinks.forEach((kink, at) => {
      const [start, first, second] = goals.map((goal) => goal[at]!);
      const change = Math.abs(first! - start!) + Math.abs(second! - first!);
      expect(kink).toBeLessThanOrEqual(pace.cameraRate ** 2 * change * frame + 1e-6);
    });
  });

  test('speed_is_the_same_before_and_after', () => {
    const camera = cameraAt();
    camera.go(room('ceo'));
    run(camera, 0.2 - frame);
    const one = camera.lens.x;
    camera.step(frame, companyOf());
    const two = camera.lens.x;
    camera.go(room('archive'));
    camera.step(1e-4, companyOf());
    const after = (camera.lens.x - two) / 1e-4;
    expect(after / ((two - one) / frame)).toBeCloseTo(1, 1);
  });

  test('the_azimuth_takes_the_short_way', () => {
    const company = companyOf(figureAt('a', 5, 5, { yaw: 2 * Math.PI + 1.2 }));
    const camera = cameraAt(company);
    camera.go({ level: 'person', person: 'a' });
    const motion = new Motion(camera);
    motion.watch(200, company);
    expect(camera.lens.azimuth).toBeCloseTo(0.7, 3);
    expect(motion.steps[4]).toBeLessThan(0.02);
  });

  test('person_and_walk_follow_the_figure', () => {
    const walker = { ...figureAt('ceo', 5, 5) };
    const company = companyOf(walker);
    const camera = cameraAt(company);
    camera.go({ level: 'walk' });
    run(camera, 3, company);
    expect(camera.lens.azimuth).toBeCloseTo(0.62, 6);
    Object.assign(walker, { x: 9, z: 7 });
    run(camera, 3, company);
    expect(camera.lens.x).toBeCloseTo(9, 3);
    expect(camera.lens.z).toBeCloseTo(7, 3);
  });
});

describe('the_hand_takes_over', () => {
  const at = { x: 500, y: 600 };

  test('point_under_the_finger_stays', () => {
    for (const view of ['solid', 'dots'] as const) {
      const camera = cameraAt();
      camera.view(view, 1);
      camera.settle();
      const grip = camera.grip(at)!;
      const { point } = grip;
      for (let index = 1; index <= 30; index += 1) {
        const finger = { x: at.x + index * 4, y: at.y - index * 3 };
        camera.carry(grip, finger);
        camera.step(frame, companyOf());
        const screen = camera.project({ x: point.x, y: 0, z: point.z });
        expect(screen.x).toBeCloseTo(finger.x, 3);
        expect(screen.y).toBeCloseTo(finger.y, 3);
      }
    }
  });

  test('a_grip_in_the_middle_of_a_move_brakes_softly', () => {
    const camera = cameraAt();
    camera.go(room('ceo'));
    run(camera, 0.2);
    const motion = new Motion(camera);
    motion.watch(2);
    const grip = camera.grip(at)!;
    const { point } = grip;
    motion.watch(120, companyOf(), () => camera.carry(grip, at));
    const screen = camera.project({ x: point.x, y: 0, z: point.z });
    expect(screen.x).toBeCloseTo(at.x, 0);
    expect(screen.y).toBeCloseTo(at.y, 0);
    // braking is no harder than setting out
    const fromRest = cameraAt();
    fromRest.go(room('ceo'));
    const setting = new Motion(fromRest);
    setting.watch(120);
    motion.kinks.forEach((kink, index) => {
      expect(kink).toBeLessThanOrEqual(setting.kinks[index]! + 1e-6);
    });
  });

  test('letting_go_glides_out_with_the_speed', () => {
    const camera = cameraAt();
    const grip = camera.grip(at)!;
    let step = 0;
    const motion = new Motion(camera);
    motion.watch(20, companyOf(), () => camera.carry(grip, { x: at.x + 6 * ++step, y: at.y }));
    const speed = () => {
      const from = camera.lens.x;
      camera.step(frame, companyOf());
      return (camera.lens.x - from) / frame;
    };
    camera.carry(grip, { x: at.x + 6 * ++step, y: at.y });
    const held = speed();
    camera.release();
    expect(speed() / held).toBeGreaterThan(0.85);
    expect(speed() / held).toBeLessThan(1);
    const stopped = camera.lens.x;
    run(camera, 3);
    expect(Math.sign(camera.lens.x - stopped)).toBe(Math.sign(held));
    const rest = camera.lens.x;
    run(camera, 1);
    expect(camera.lens.x).toBeCloseTo(rest, 4);
  });

  test('a_grip_takes_the_goal_away_at_once', () => {
    const camera = cameraAt();
    camera.go(room('ceo'));
    camera.step(frame, companyOf());
    camera.turn(0.1, 0);
    run(camera, 3);
    expect(size(camera)).toBeGreaterThan(40 * spreads.solid);
  });

  test('turning_stays_between_the_floor_and_the_sky', () => {
    const camera = cameraAt();
    camera.turn(0, 9);
    run(camera, 3);
    expect(camera.lens.polar).toBeCloseTo(1.42, 3);
    camera.turn(0, -9);
    run(camera, 3);
    expect(camera.lens.polar).toBeCloseTo(0.12, 3);
  });

  test('the_wheel_keeps_the_point_under_the_pointer', () => {
    const camera = cameraAt();
    const point = camera.floorAt(at.x, at.y)!;
    camera.zoom(0.6, at);
    for (let index = 0; index < 90; index += 1) {
      camera.step(frame, companyOf());
      const screen = camera.project({ x: point.x, y: 0, z: point.z });
      expect(screen.x).toBeCloseTo(at.x, 3);
      expect(screen.y).toBeCloseTo(at.y, 3);
    }
    expect(size(camera) / spreads.solid).toBeCloseTo(48, 1);
  });

  test('wheel_steps_on_the_way_do_not_jolt', () => {
    const camera = cameraAt();
    const motion = new Motion(camera);
    motion.watch(120, companyOf(), (index) => {
      if (index % 8 === 0 && index < 40) camera.zoom(0.85, { x: 300 + index * 20, y: 500 });
    });
    camera.go(room('dev'));
    motion.watch(120);
    expect(Math.max(...motion.kinks)).toBeLessThan(6);
  });
});

test('change_of_view_keeps_the_size', () => {
  const camera = cameraAt();
  camera.go(room('dev'));
  camera.settle();
  const before = size(camera);
  for (const share of [0, 0.25, 0.5, 0.75, 1]) {
    camera.view('dots', share);
    camera.step(0, companyOf());
    expect(size(camera)).toBeCloseTo(before, 9);
    expect(camera.lens.spread).toBeCloseTo(spreads.solid ** (1 - share) * spreads.dots ** share, 9);
  }
  camera.view('solid', 0);
  camera.step(0, companyOf());
  expect(camera.lens.spread).toBeCloseTo(spreads.dots, 9);
});

test('far_and_near_feel_equal', () => {
  const shares = [10, 60].map((start) => {
    const camera = cameraAt();
    camera.zoom(start / 80, null);
    run(camera, 3);
    camera.zoom(1.5, null);
    run(camera, 0.2);
    return Math.log(size(camera) / spreads.solid / start) / Math.log(1.5);
  });
  expect(shares[0]).toBeCloseTo(shares[1]!, 4);
  expect(shares[0]).toBeCloseTo(
    1 - (1 + pace.cameraRate * 0.2) * Math.exp(-pace.cameraRate * 0.2),
    2,
  );
});

test('covered_edges_move_the_middle', () => {
  const camera = cameraAt();
  camera.cover({ top: 40, right: 372, bottom: 0, left: 0 });
  camera.step(frame, companyOf());
  expect(camera.project(camera.lens).x).toBeGreaterThan(700);
  run(camera, 3);
  const middle = camera.project(camera.lens);
  expect(middle.x).toBeCloseTo((1440 - 372) / 2, 2);
  expect(middle.y).toBeCloseTo(40 + (900 - 40) / 2, 2);
});

test('motion_off_jumps_to_the_goal', () => {
  const camera = cameraAt();
  camera.motion(false);
  camera.go(room('ceo'));
  camera.step(frame, companyOf());
  const there = { ...camera.lens };
  run(camera, 1);
  expect(camera.lens).toEqual(there);
  expect(there.x).toBe(3.5);

  const grip = camera.grip({ x: 700, y: 500 })!;
  const { point } = grip;
  camera.carry(grip, { x: 800, y: 500 });
  camera.step(frame, companyOf());
  expect(camera.project({ ...point, y: 0 }).x).toBeCloseTo(800, 3);
  camera.release();
  const left = { ...camera.lens };
  run(camera, 1);
  expect(camera.lens).toEqual(left);
});

test('near_and_far_follow_the_reference', () => {
  const camera = cameraAt();
  camera.view('dots', 1);
  camera.settle();
  const eye = size(camera) / spreads.solid;
  const distance = camera.lens.distance;
  expect(camera.three.near).toBeCloseTo(Math.max(0.15, eye * 0.12, distance - 75), 6);
  expect(camera.three.far).toBeCloseTo(Math.max(260, distance + 120), 6);
});

describe('zoom_steps_do_not_flicker', () => {
  const under = { x: 720, y: 450 };

  function zoomer() {
    const camera = cameraAt();
    camera.view('dots', 1);
    camera.go({ level: 'floor' });
    camera.settle();
    const places: string[] = [];
    const zoom = (factor: number) => {
      zoomBy(camera, factor, under, (place) => places.push(place.level));
      run(camera, 1);
    };
    return { camera, places, zoom };
  }

  test('in_and_out_across_every_step', () => {
    const { places, zoom } = zoomer();
    const until = (level: string, factor: number) => {
      for (let index = 0; index < 20 && places.at(-1) !== level; index += 1) zoom(factor);
    };
    until('overview', 1.1);
    expect(places).toEqual(['overview']);
    until('floor', 1 / 1.1);
    expect(places).toEqual(['overview', 'floor']);
    until('room', 1 / 1.1);
    expect(places).toEqual(['overview', 'floor', 'room']);
    zoom(1.1);
    zoom(1 / 1.1);
    zoom(1.1);
    zoom(1 / 1.1);
    expect(places).toEqual(['overview', 'floor', 'room']);
    until('floor', 1.1);
    zoom(1 / 1.1);
    zoom(1.1);
    expect(places).toEqual(['overview', 'floor', 'room', 'floor']);
  });

  test('the_solid_view_has_no_steps', () => {
    const { camera, places, zoom } = zoomer();
    camera.view('solid', 1);
    for (let index = 0; index < 20; index += 1) zoom(1 / 1.2);
    expect(places).toEqual([]);
    expect(size(camera) / spreads.solid).toBeCloseTo(3, 3);
  });
});

const notch = Math.exp(100 * 0.0011);

describe('the_edge_of_the_floor', () => {
  const cases = [
    ['ceo', 8, { x: 1290, y: 750 }],
    ['server', 4, { x: 150, y: 150 }],
  ] as const;

  test.for(cases)('a_drag_after_zooming_out_in_%s_does_not_jump', ([id, notches, pointer]) => {
    // one way of the two leads further off the floor and stops there
    const moves = [6, -6].map((way) => {
      const camera = cameraAt();
      camera.go(room(id));
      camera.settle();
      for (let index = 0; index < notches; index += 1) camera.zoom(notch, pointer);
      run(camera, 3);
      const grip = camera.grip({ x: 700, y: 450 })!;
      camera.carry(grip, { x: 700 + way, y: 450 });
      camera.step(frame, companyOf());
      const seen = camera.project({ x: grip.point.x, y: 0, z: grip.point.z });
      camera.release();
      run(camera, 3);
      expect(camera.lens.x).toBeGreaterThanOrEqual(-0.01);
      expect(camera.lens.x).toBeLessThanOrEqual(34.01);
      return Math.hypot(seen.x - 700, seen.y - 450);
    });
    expect(Math.max(...moves)).toBeLessThan(6.01);
    expect(Math.max(...moves)).toBeGreaterThan(3);
  });

  test('the_next_notch_keeps_the_point_under_the_pointer', () => {
    const camera = cameraAt();
    camera.go(room('ceo'));
    camera.settle();
    const pointer = { x: 1290, y: 750 };
    const point = camera.floorAt(pointer.x, pointer.y)!;
    for (let index = 0; index < 10; index += 1) {
      camera.zoom(notch, pointer);
      run(camera, 1);
      const seen = camera.project({ x: point.x, y: 0, z: point.z });
      expect(seen.x).toBeCloseTo(pointer.x, 0);
      expect(seen.y).toBeCloseTo(pointer.y, 0);
    }
  });
});

describe('a_drag_near_the_horizon_does_not_throw_the_floor', () => {
  function tilted() {
    const camera = cameraAt();
    camera.turn(0, 9);
    run(camera, 1);
    camera.release();
    run(camera, 3);
    expect(camera.lens.polar).toBeCloseTo(1.42, 3);
    return camera;
  }

  test.for([60, 250, 299])('from_height_%i', (y) => {
    const camera = tilted();
    const middle = { ...camera.lens };
    const before = camera.project({ x: middle.x, y: 0, z: middle.z });
    const grip = camera.grip({ x: 720, y })!;
    camera.carry(grip, { x: 720, y: y + 6 });
    camera.step(frame, companyOf());
    const after = camera.project({ x: middle.x, y: 0, z: middle.z });
    const moved = Math.hypot(after.x - before.x, after.y - before.y);
    expect(moved).toBeGreaterThan(2);
    expect(moved).toBeLessThan(20);
  });

  test('a_finger_moving_up_stops_at_the_limit', () => {
    const camera = tilted();
    const grip = camera.grip({ x: 720, y: 340 })!;
    const middleAt = (y: number) => {
      camera.carry(grip, { x: 720, y });
      run(camera, 0.5);
      return camera.lens.z;
    };
    const near = middleAt(320);
    expect(near).toBeLessThan(29.9);
    expect(middleAt(200)).toBeCloseTo(near, 9);
  });
});

test.for([3, 7, 11, 13, 17, 23, 29])('a_touch_screen_slower_than_the_picture_%i', (late) => {
  const camera = cameraAt();
  const grip = camera.grip({ x: 400, y: 450 })!;
  const drawn = 1 / 82;
  const sent = 60;
  let x = 0;
  for (let index = 1; index <= 60 + late; index += 1) {
    camera.carry(grip, { x: 400 + 6 * Math.floor(index * drawn * sent), y: 450 });
    camera.step(drawn, companyOf());
    if (index === 30) x = camera.lens.x;
  }
  const mean = (camera.lens.x - x) / ((30 + late) * drawn);
  camera.release();
  const from = camera.lens.x;
  camera.step(1e-4, companyOf());
  expect((camera.lens.x - from) / 1e-4 / mean).toBeGreaterThan(0.75);
  expect((camera.lens.x - from) / 1e-4 / mean).toBeLessThan(1.25);
});

test('a_view_told_every_frame_leaves_the_camera_to_the_user', () => {
  const camera = cameraAt();
  camera.turn(0.2, 0);
  run(camera, 1);
  camera.release();
  run(camera, 3);
  expect(camera.lens.azimuth).toBeGreaterThan(0.8);
  const turned = camera.lens.azimuth;
  for (let index = 0; index < 120; index += 1) {
    camera.view('solid', 1);
    camera.step(frame, companyOf());
  }
  expect(camera.lens.azimuth).toBeCloseTo(turned, 3);
});

test('a_phone_can_zoom_out_beyond_its_overview', () => {
  const camera = cameraAt(companyOf(), 390, 844);
  const overview = camera.distance;
  camera.zoom(1.2, null);
  expect(camera.distance).toBeCloseTo(overview * 1.2, 6);
});

test('a_walk_before_the_first_picture_looks_as_the_overview_does', () => {
  const company = companyOf(figureAt('ceo', 5, 5));
  const camera = new OfficeCamera();
  camera.free({ width: 1440, height: 900 });
  camera.go({ level: 'walk' });
  camera.step(frame, company);
  expect(camera.lens.azimuth).toBeCloseTo(0.62, 9);
  expect(camera.lens.x).toBe(5);
});

test('a_room_far_away_is_not_left_at_once', () => {
  const camera = cameraAt(companyOf(), 390, 844);
  camera.view('dots', 1);
  camera.go(room('pause'));
  camera.settle();
  const places: string[] = [];
  zoomBy(camera, 1.05, null, (place) => places.push(place.level));
  expect(places).toEqual([]);
});

test('a_small_step_keeps_the_overview', () => {
  const camera = cameraAt();
  camera.view('dots', 1);
  camera.settle();
  const places: string[] = [];
  zoomBy(camera, 0.9, null, (place) => places.push(place.level));
  expect(places).toEqual([]);
});

test('a_desk_is_covered_as_it_is_turned', () => {
  const desk = { yaw: Math.PI / 2, width: 2 };
  expect(covers(desk, 0.3, 0.9)).toBe(true);
  expect(covers(desk, 0.9, 0.3)).toBe(false);
  expect(covers({ yaw: Math.PI / 4, width: 2 }, 0.6, -0.6)).toBe(true);
  expect(covers({ yaw: Math.PI / 4, width: 2 }, 0.6, 0.6)).toBe(false);
  // past the end of the desk
  expect(covers({ yaw: Math.PI / 4, width: 2 }, 0.8, -0.8)).toBe(false);
});

test('zooming_at_the_void_stays_by_the_house', () => {
  const camera = cameraAt();
  for (let index = 0; index < 12; index += 1) {
    camera.zoom(0.8, { x: 20, y: 880 });
    run(camera, 1);
  }
  expect(camera.lens.x).toBeGreaterThanOrEqual(0);
  expect(camera.lens.z).toBeLessThanOrEqual(30);
});

test('a_finger_does_not_take_a_person_view_away', () => {
  const company = companyOf(figureAt('a', 10, 12));
  const camera = cameraAt(company);
  camera.go({ level: 'person', person: 'a' });
  run(camera, 0.1, company);
  camera.carry({ point: { x: 1, z: 1 }, drop: 0 }, { x: 500, y: 500 });
  run(camera, 3, company);
  expect(camera.lens.distance).toBeCloseTo(7.2, 3);
});

test('a_quick_notch_elsewhere_keeps_its_own_point', () => {
  const camera = cameraAt();
  camera.zoom(0.7, { x: 400, y: 500 });
  run(camera, 0.1);
  const pointer = { x: 1100, y: 600 };
  const point = camera.floorAt(pointer.x, pointer.y)!;
  camera.zoom(0.7, pointer);
  run(camera, 3);
  const seen = camera.project({ x: point.x, y: 0, z: point.z });
  expect(seen.x).toBeCloseTo(pointer.x, 0);
  expect(seen.y).toBeCloseTo(pointer.y, 0);
});

test('moved_says_whether_the_picture_changed', () => {
  const camera = cameraAt();
  camera.motion(false);
  camera.step(frame, companyOf());
  expect(camera.moved).toBe(false);
  camera.go({ level: 'room', room: 'dev' });
  camera.step(frame, companyOf());
  expect(camera.moved).toBe(true);
  camera.step(frame, companyOf());
  expect(camera.moved).toBe(false);
  camera.cover({ top: 40, right: 0, bottom: 0, left: 0 });
  camera.step(frame, companyOf());
  expect(camera.moved).toBe(true);
});

describe('a_change_of_view_at_a_person_keeps_them_in_the_picture', () => {
  const person = { level: 'person', person: 'a' } as const;
  const change = (
    camera: OfficeCamera,
    to: 'solid' | 'dots',
    company: ReturnType<typeof companyOf>,
  ) => {
    const motion = new Motion(camera);
    const angles: number[] = [];
    motion.watch(150, company, (index) => {
      camera.view(to, Math.min(1, index / 90));
      angles.push(camera.lens.azimuth);
    });
    return { motion, angles };
  };

  test.for([0, 2, 4])('to_the_dots_and_back_with_yaw_%i', (yaw) => {
    const company = companyOf(figureAt('a', 5, 12, { yaw, seated: 1 }));
    const camera = cameraAt(company);
    camera.go(person);
    run(camera, 4, company);
    const faced = camera.lens.azimuth;
    for (const to of ['dots', 'solid', 'dots'] as const) {
      const { motion, angles } = change(camera, to, company);
      // the face stays towards the lens the whole way
      expect(Math.min(...angles.map((angle) => Math.cos(angle - yaw)))).toBeGreaterThan(0.6);
      expect(Math.max(...angles.map((angle) => Math.abs(angle - faced)))).toBeLessThan(0.01);
      expect(motion.steps[3]).toBeLessThan(0.05);
    }
  });

  test('back_to_3d_from_behind_turns_to_the_face', () => {
    const company = companyOf(figureAt('a', 5, 12, { yaw: 3.6 }));
    const camera = cameraAt(company);
    camera.view('dots', 1);
    camera.go(person);
    run(camera, 4, company);
    expect(camera.lens.azimuth).toBeCloseTo(0.42, 2);
    change(camera, 'solid', company);
    run(camera, 3, company);
    expect(Math.cos(camera.lens.azimuth - 3.1)).toBeCloseTo(1, 2);
  });
});

describe('the_camera_looks_under_a_lamp', () => {
  const behind = () => companyOf(figureAt('ceo', 3.6, 2.27, { seated: 1 }));

  test('at_the_desk_in_the_dotted_room_and_softly', () => {
    const company = behind();
    const camera = cameraAt(company);
    camera.view('dots', 1);
    camera.go(room('ceo'));
    const motion = new Motion(camera);
    motion.watch(240, company);
    expect(camera.lens.polar).toBeGreaterThan(0.85);
    expect(camera.lens.polar).toBeLessThan(1.2);
    expect(Math.max(...motion.steps)).toBeLessThan(2);
    expect(motion.kinks[5]).toBeLessThan(0.3);
  });

  test('a_walk_past_it_has_no_jump', () => {
    const walker = figureAt('ceo', 1.5, 2.2);
    const company = companyOf(walker);
    const camera = cameraAt(company);
    camera.go({ level: 'walk' });
    run(camera, 4, company);
    let highest = camera.lens.polar;
    const motion = new Motion(camera);
    motion.watch(240, company, (index) => {
      Object.assign(walker, { x: 1.5 + Math.min(index, 180) * (1.75 / 60) });
      highest = Math.max(highest, camera.lens.polar);
    });
    expect(highest).toBeGreaterThan(1.12);
    expect(motion.steps[5]).toBeLessThan(0.02);
    expect(motion.kinks[5]).toBeLessThan(0.1);
  });
});

describe('somebody_looked_at_through_a_change_of_view', () => {
  const away = () => companyOf(figureAt('a', 20.5, 24.5, { yaw: 0.42 + 2.2, speed: 0 }));

  test('is_not_shown_from_behind_in_the_solid_view', () => {
    const company = away();
    const camera = cameraAt(company);
    camera.view('dots', 1);
    camera.go({ level: 'person', person: 'a' });
    camera.settle();
    camera.view('solid', 1);
    camera.settle();
    expect(Math.cos(camera.lens.azimuth - company.figures[0]!.yaw)).toBeGreaterThan(Math.cos(1.3));
  });

  test('leaves_no_angle_to_the_next_one', () => {
    const company = companyOf(
      figureAt('a', 24, 26, { yaw: 0, speed: 0 }),
      figureAt('b', 20, 24.5, { yaw: 1.42, speed: 0 }),
    );
    const camera = cameraAt(company);
    camera.view('dots', 1);
    camera.go({ level: 'person', person: 'a' });
    camera.settle();
    camera.view('solid', 1);
    camera.go({ level: 'person', person: 'b' });
    camera.settle();
    expect(camera.lens.azimuth).toBeCloseTo(1.42 - 0.5, 4);
  });
});

test('a_hand_on_a_picture_without_a_size_takes_nothing', () => {
  const camera = new OfficeCamera();
  let steered = 0;
  camera.steered = () => (steered += 1);
  camera.zoom(1 / 1.2, null);
  camera.swing(0.3, 0);
  camera.turn(0.3, 0);
  camera.stretch(0.8);
  camera.slide(1, 1);
  camera.free({ width: 1440, height: 900 });
  camera.step(frame, companyOf());
  const fresh = cameraAt();
  expect(camera.lens).toEqual(fresh.lens);
  expect(steered).toBe(0);
});
