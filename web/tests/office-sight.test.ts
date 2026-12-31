import { Box3, Ray, Vector3 } from 'three';
import { describe, expect, test } from 'vitest';
import type { OfficeCamera } from '../src/office/camera/camera';
import { clearAzimuth, duck, hidden, lampHides, standingHead } from '../src/office/camera/sight';
import { shotOf } from '../src/office/camera/shots';
import { open } from '../src/office/floor/grid';
import { pieces, type Piece } from '../src/office/floor/pieces';
import { seats } from '../src/office/floor/seats';
import type { ViewId } from '../src/office/office';
import { cameraAt, companyOf, figureAt, Motion, run } from './support/officeCamera';
import { headOf, places, without, type Resting } from './support/officePlaces';
import { seenShare } from './support/officeSightlines';

const views: readonly ViewId[] = ['solid', 'dots'];
const usual = { solid: (yaw: number) => yaw - 0.5, dots: () => 0.42 };
const person = { level: 'person', person: 'a' } as const;

const standingAt = (place: Resting, speed = 0) =>
  figureAt('a', place.x, place.z, { yaw: place.yaw, seated: place.seated, speed });

function lookingAt(view: ViewId, place: Resting) {
  const figure = standingAt(place);
  const company = companyOf(figure);
  const camera = cameraAt(company);
  camera.view(view, 1);
  camera.go(person);
  camera.settle();
  return { camera, company, figure };
}

const seen = (camera: OfficeCamera, place: Resting) =>
  seenShare(headOf(place), camera.three.position, without(place));

const lineOf = (view: ViewId, place: Resting) =>
  shotOf(
    view,
    person,
    { width: 1440, height: 900, edges: { top: 0, right: 0, bottom: 0, left: 0 } },
    { room: null, figure: standingAt(place) },
  );

const named = (id: string) => places.find((place) => place.id === id)!;

test.each(views)('every_head_is_seen_from_where_the_camera_goes_%s', (view) => {
  const unseen = places.filter((place) => seen(lookingAt(view, place).camera, place) < 0.6);
  expect(unseen.map((place) => place.id)).toEqual([]);
});

test('what_stands_before_a_head_from_the_usual_angle_is_known', () => {
  const covered = [
    'plan-board',
    'lead-4',
    'lead-3',
    'coffee',
    'tea',
    'archive-shelf-1',
    'archive-shelf-3',
    'allrounder',
    'dev-9',
    'freelance-1',
    'planning-2',
  ];
  for (const id of covered) {
    const place = named(id);
    const azimuth = usual.solid(place.yaw);
    expect(hidden(headOf(place), azimuth, lineOf('solid', place)), id).toBe(true);
  }
});

test('whatever_is_drawn_before_a_whole_head_counts', () => {
  const line = lineOf('solid', places[0]!);
  const missed = new Set<string>();
  let wholly = 0;
  for (let x = 0.4; x < 34; x += 0.6)
    for (let z = 0.4; z < 30; z += 0.6) {
      if (!open(x, z)) continue;
      const head = { x, y: standingHead, z };
      for (let turn = 0; turn < 8; turn += 1) {
        const azimuth = (turn * Math.PI) / 4;
        if (hidden(head, azimuth, line)) continue;
        const flat = Math.sin(line.polar) * line.distance;
        const lens = {
          x: x + Math.sin(azimuth) * flat,
          y: line.y + Math.cos(line.polar) * line.distance,
          z: z + Math.cos(azimuth) * flat,
        };
        if (seenShare(head, lens) > 0) continue;
        wholly += 1;
        const culprit = pieces.find((piece) => seenShare(head, lens, (one) => one === piece) === 0);
        if (culprit) missed.add(culprit.kind);
      }
    }
  expect([...missed], `${wholly} heads`).toEqual([]);
});

describe('what_counts_as_in_the_way', () => {
  const line = { y: 1.12, polar: 1.22, distance: 7.2 };

  test('the_number_board_before_somebody_in_the_north_corridor', () => {
    expect(hidden({ x: 20.6, y: standingHead, z: 6.4 }, 0, line)).toBe(false);
    expect(hidden({ x: 17.6, y: standingHead, z: 6.4 }, 0, line)).toBe(true);
    expect(hidden({ x: 17.6, y: standingHead, z: 8.2 }, Math.PI, line)).toBe(true);
  });

  test('a_hanging_lamp', () => {
    const lamp = pieces.find((piece): piece is Extract<Piece, { kind: 'pendant' }> => {
      return piece.kind === 'pendant' && piece.radius > 0.3 && piece.x > 10;
    })!;
    const head = { x: lamp.x, y: standingHead, z: lamp.z - 1.5 };
    expect(seenShare(head, { x: lamp.x, y: 3.58, z: head.z + 6.76 }, onlyLamps)).toBeLessThan(0.5);
    expect(hidden(head, 0, line)).toBe(true);
  });
});

const onlyLamps = (piece: Piece) => piece.kind === 'pendant';

test('a_free_view_stays_as_usual_and_a_hidden_one_goes_to_the_face', () => {
  let turned = 0;
  for (const view of views)
    for (const place of places) {
      const head = headOf(place);
      const shot = lineOf(view, place);
      const wanted = usual[view](place.yaw);
      const chosen = clearAzimuth(head, shot, wanted, place.yaw);
      if (!hidden(head, wanted, shot)) {
        expect(chosen).toBe(wanted);
        continue;
      }
      turned += 1;
      expect(hidden(head, chosen, shot), place.id).toBe(false);
      // nothing nearer to the face was free
      const off = Math.acos(Math.cos(chosen - place.yaw));
      for (let less = 0; less < off - 0.01; less += 0.2)
        for (const side of [less, -less])
          expect(hidden(head, place.yaw + side, shot), place.id).toBe(true);
    }
  expect(turned).toBeGreaterThan(0);
});

test('the_person_view_turns_once_and_then_holds_while_they_walk', () => {
  const spot = named('archive-shelf-1');
  const { camera, company, figure } = lookingAt('solid', spot);
  expect(Math.cos(camera.lens.azimuth - usual.solid(spot.yaw))).toBeLessThan(0.99);
  const held = camera.lens.azimuth;
  for (let step = 0; step < 120; step += 1) {
    Object.assign(figure, { x: spot.x - step / 60, speed: 1 });
    run(camera, 1 / 60, company);
  }
  expect(camera.lens.azimuth).toBeCloseTo(held, 6);
});

// walks in frames from one place to the other, then rests there
function walk(camera: OfficeCamera, company: ReturnType<typeof companyOf>, to: Resting) {
  const figure = company.figures[0]!;
  const from = { x: figure.x, z: figure.z };
  for (let step = 1; step <= 120; step += 1) {
    const part = step / 120;
    Object.assign(figure, {
      x: from.x + (to.x - from.x) * part,
      z: from.z + (to.z - from.z) * part,
      seated: 0,
      speed: 1,
    });
    camera.step(1 / 60, company);
  }
  Object.assign(figure, { yaw: to.yaw, seated: to.seated, speed: 0 });
}

describe('where_somebody_stops', () => {
  test.each(['archive-shelf-1', 'lead-3', 'lead-4', 'planning-1', 'dev-9', 'freelance-1'])(
    'the_head_is_seen_at_%s',
    (id) => {
      const { camera, company } = lookingAt('solid', named('tea'));
      walk(camera, company, named(id));
      const motion = new Motion(camera);
      motion.watch(240, company);
      expect(seen(camera, named(id))).toBeGreaterThanOrEqual(0.6);
      // softly: no more than the springs of the camera make of half a turn
      expect(motion.steps[4]).toBeLessThan(0.12);
    },
  );

  test('a_free_angle_is_not_changed', () => {
    const { camera, company } = lookingAt('solid', named('stretch'));
    const held = camera.lens.azimuth;
    walk(camera, company, named('punching-bag'));
    run(camera, 3, company);
    expect(camera.lens.azimuth).toBeCloseTo(held, 6);
  });

  test('an_angle_set_by_hand_stays', () => {
    const { camera, company } = lookingAt('solid', named('tea'));
    camera.turn(0.01, 0);
    run(camera, 1, company);
    camera.release();
    run(camera, 2, company);
    const held = camera.lens.azimuth;
    walk(camera, company, named('lead-3'));
    run(camera, 3, company);
    expect(camera.lens.azimuth).toBeCloseTo(held, 6);
  });
});

const lamps = pieces.filter((piece) => piece.kind === 'pendant');
const walkViews = [
  { azimuth: 0.62, polar: 1.1, y: 1.15, distance: 11.5 },
  { azimuth: 0.42, polar: 0.88, y: 1.15, distance: 563 },
  { azimuth: 2.4, polar: 1.3, y: 1.15, distance: 11.5 },
  { azimuth: -1.8, polar: 0.6, y: 1.15, distance: 11.5 },
];

// every step of the floor the CEO can stand on within three metres of a lamp
const nearLamps = lamps.flatMap((lamp) => {
  const spots: { x: number; y: number; z: number }[] = [];
  for (let x = lamp.x - 3; x <= lamp.x + 3; x += 0.1)
    for (let z = lamp.z - 3; z <= lamp.z + 3; z += 0.1)
      if (open(x, z)) spots.push({ x, y: standingHead, z });
  return spots;
});

test('no_lamp_hides_the_head_of_a_walker', () => {
  for (const view of walkViews) {
    const { azimuth, polar, y, distance } = view;
    const lensAt = (head: (typeof nearLamps)[number], down: number) => ({
      x: head.x + Math.sin(azimuth) * Math.sin(polar + down) * distance,
      y: y + Math.cos(polar + down) * distance,
      z: head.z + Math.cos(azimuth) * Math.sin(polar + down) * distance,
    });
    let covered = 0;
    let still = 0;
    let idle = 0;
    for (const head of nearLamps) {
      const down = duck(head, azimuth, view);
      const free = seenShare(head, lensAt(head, 0), onlyLamps);
      if (free < 0.5) {
        covered += 1;
        if (seenShare(head, lensAt(head, down), onlyLamps) < 0.5) still += 1;
      }
      if (down > 0.1 && free === 1) idle += 1;
    }
    expect(still, `${azimuth} of ${covered}`).toBe(0);
    expect(idle / nearLamps.length, `${azimuth} ${polar}`).toBeLessThan(0.02);
  }
});

test('the_lamp_at_the_desk_of_the_ceo_is_looked_under', () => {
  const desk = seats.find((seat) => seat.id === 'ceo')!;
  const head = headOf({ x: desk.x, z: desk.z, seated: 1 });
  const line = { y: 1.15, polar: 0.72, distance: 700 };
  expect(lampHides(head, 0, line)).toBe(true);
  const down = duck(head, 0, line);
  expect(lampHides(head, 0, { ...line, polar: line.polar + down })).toBe(false);
  expect(down).toBeLessThan(0.45);
});

test('far_from_lamps_nothing_changes', () => {
  expect(duck({ x: 2, y: standingHead, z: 8 }, 0.62, walkViews[0]!)).toBe(0);
});

const walking = (x: number, z: number) => {
  const ceo = figureAt('ceo', x, z, { speed: 0 });
  const company = companyOf(ceo);
  const camera = cameraAt(company);
  camera.go({ level: 'walk' });
  // the second time from where the camera stands then
  camera.settle();
  camera.settle();
  return { ceo, company, camera };
};

// in front of the lamp of the lounge as the walking camera sees it
const underLamp = () => {
  const lamp = { x: 11.6, z: 17.6 };
  return { x: lamp.x - Math.sin(0.62) * 1.4, z: lamp.z - Math.cos(0.62) * 1.4 };
};

describe('the_dip_of_the_walk', () => {
  test('passing_a_lamp_the_camera_never_jumps', () => {
    for (const view of views) {
      const { ceo, company, camera } = walking(8, 16.6);
      camera.view(view, 1);
      camera.settle();
      camera.settle();
      const motion = new Motion(camera);
      let deepest = 0;
      motion.watch(600, company, (frame) => {
        Object.assign(ceo, { x: 8 + frame / 80, z: 16.6 });
        deepest = Math.max(deepest, camera.lens.polar);
      });
      expect(motion.steps[5]).toBeLessThan(0.02);
      expect(deepest).toBeGreaterThan(view === 'solid' ? 1.15 : 0.95);
    }
  });

  test('ends_with_the_walk', () => {
    const spot = underLamp();
    const { company, camera } = walking(spot.x, spot.z);
    expect(camera.lens.polar).toBeGreaterThan(1.2);
    camera.go({ level: 'room', room: 'quality' });
    run(camera, 3, company);
    expect(camera.lens.polar).toBeCloseTo(0.95, 4);
  });

  test('never_goes_against_an_angle_set_by_hand', () => {
    const { ceo, company, camera } = walking(8, 16);
    camera.turn(0, 0.6 - camera.lens.polar);
    run(camera, 1, company);
    camera.release();
    run(camera, 3, company);
    const held = camera.lens.polar;
    expect(held).toBeCloseTo(0.6, 2);
    for (let frame = 0; frame < 600; frame += 1) {
      Object.assign(ceo, { x: 8 + frame / 80 });
      camera.step(1 / 60, company);
      expect(camera.lens.polar).toBeCloseTo(held, 6);
    }
  });

  test('stays_as_seen_when_the_hand_takes_over', () => {
    const spot = underLamp();
    const { company, camera } = walking(spot.x, spot.z);
    const before = camera.lens.polar;
    camera.swing(0.3, 0);
    camera.step(1 / 60, company);
    expect(camera.lens.polar).toBeCloseTo(before, 6);
    run(camera, 3, company);
    expect(camera.lens.polar).toBeCloseTo(before, 6);
  });

  // lamps only cover a head close by, so no dip ever comes near the limit of a turn by hand
  test('never_reaches_the_flattest_look_anywhere_in_the_house', () => {
    let flattest = 0;
    for (const view of walkViews.slice(0, 2))
      for (const head of nearLamps)
        flattest = Math.max(flattest, view.polar + duck(head, view.azimuth, view));
    expect(flattest).toBeLessThan(1.42);
  });
});

test.each([
  ['a_sheet_and_the_chat_open', 1440, 900, { top: 56, right: 372, bottom: 0, left: 420 }],
  ['a_phone_with_the_lower_part_covered', 390, 844, { top: 0, right: 0, bottom: 464, left: 0 }],
] as const)('the_one_looked_at_stays_seen_in_the_free_part_with_%s', (_, width, height, edges) => {
  for (const place of places) {
    const company = companyOf(standingAt(place));
    const camera = cameraAt(company, width, height);
    camera.cover(edges);
    camera.go(person);
    camera.settle();
    const head = headOf(place);
    const at = camera.project(head);
    expect(at.x, place.id).toBeGreaterThan(edges.left + 20);
    expect(at.x, place.id).toBeLessThan(width - edges.right - 20);
    expect(at.y, place.id).toBeGreaterThan(edges.top + 20);
    expect(at.y, place.id).toBeLessThan(height - edges.bottom - 20);
    expect(seen(camera, place), place.id).toBeGreaterThanOrEqual(0.6);
  }
});

test.each(views)('no_tube_crosses_the_face_of_the_one_visited_%s', (view) => {
  const tubes = pieces
    .filter((piece) => piece.kind === 'tube')
    .map(({ x, z, length }) => {
      return new Box3(
        new Vector3(x - length / 2, 2.54, z - 0.03),
        new Vector3(x + length / 2, 2.58, z + 0.03),
      );
    });
  const crossed = places.filter((place) => {
    const lens = lookingAt(view, place).camera.three.position;
    const head = headOf(place);
    // from the chin to the hair
    return Array.from({ length: 31 }, (_, step) => step / 100 - 0.1).some((lift) => {
      const point = new Vector3(head.x, head.y + lift, head.z);
      const ray = new Ray(point, lens.clone().sub(point).normalize());
      return tubes.some((tube) => ray.intersectsBox(tube));
    });
  });
  expect(crossed.map((place) => place.id)).toEqual([]);
});

test('the_hair_of_the_ceo_stays_whole_under_his_own_lamp', () => {
  const own = lamps.find((lamp) => lamp.x < 7 && lamp.z < 7)!;
  // without the rim, where the dip only sets in
  const core = own.radius / 2;
  const lampBox = new Box3(
    new Vector3(own.x - core, own.height - 0.02, own.z - core),
    new Vector3(own.x + core, own.height + 0.22, own.z + core),
  );
  const hair = 0.2;
  for (const { azimuth, polar, y, distance } of walkViews.slice(0, 2)) {
    const cut: string[] = [];
    let flattest = 0;
    for (let x = own.x - 2.5; x <= own.x + 2.5; x += 0.1)
      for (let z = own.z - 2.5; z <= own.z + 2.5; z += 0.1) {
        // further off the dip only sets in
        if (!open(x, z) || Math.hypot(x - own.x, z - own.z) > 2.2) continue;
        const head = { x, y: standingHead, z };
        const down = duck(head, azimuth, { y, polar, distance });
        flattest = Math.max(flattest, polar + down);
        const point = new Vector3(x, standingHead + hair, z);
        const lens = new Vector3(
          x + Math.sin(azimuth) * Math.sin(polar + down) * distance,
          y + Math.cos(polar + down) * distance,
          z + Math.cos(azimuth) * Math.sin(polar + down) * distance,
        );
        const ray = new Ray(point, lens.sub(point).normalize());
        if (ray.intersectsBox(lampBox)) cut.push(`${x.toFixed(1)} ${z.toFixed(1)}`);
      }
    // between looking under and looking over a lamp the camera has to cross it
    expect(cut.length, `${azimuth} ${cut.join(', ')}`).toBeLessThan(4);
    // flatter than this the camera sinks behind the glass rail
    expect(flattest, `${azimuth}`).toBeLessThan(1.32);
  }
});
