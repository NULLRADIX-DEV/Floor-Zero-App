import { describe, expect, test } from 'vitest';
import { shotOf, spreads } from '../src/office/camera/shots';
import { floorSize, rooms, roomOf } from '../src/office/floor/rooms';
import type { ViewId } from '../src/office/office';
import type { Figure } from '../src/office/sim/shapes';
import { cornersOf, freeOf, seenBy, windows } from './support/officeShots';

const views: ViewId[] = ['solid', 'dots'];
const nothing = { room: null, figure: null };
const wide = spreads.solid;

const figure = { x: 4, z: 12, yaw: 1, seated: 1 } as Figure;

function outside(
  free: ReturnType<typeof freeOf>,
  lens: ReturnType<typeof shotOf>,
  corners: { x: number; z: number }[],
) {
  const width = free.width - free.edges.left - free.edges.right;
  const height = free.height - free.edges.top - free.edges.bottom;
  // the narrow free part has its own field of view, the picture keeps the window's
  const see = seenBy(
    { ...lens, spread: (lens.spread * height) / free.height },
    {
      ...free,
      width,
      height,
    },
  );
  return corners.filter(({ x, z }) => {
    const at = see(x, z);
    return Math.abs(at.x) > width / 2 + 0.5 || Math.abs(at.y) > height / 2 + 0.5;
  }).length;
}

describe('every_place_shows_its_room_whole', () => {
  test.for([...windows, [667, 375] as const])('rooms at %i x %i', ([width, height]) => {
    for (const view of views)
      for (const edges of [{}, { right: width > 820 ? 372 : 0, top: 56 }]) {
        const free = freeOf(width, height, edges);
        for (const room of rooms) {
          const lens = shotOf(view, { level: 'room', room: room.id }, free, {
            room,
            figure: null,
          });
          expect(outside(free, lens, cornersOf(room)), `${view} ${room.id}`).toBe(0);
        }
      }
  });

  test.for(windows.filter(([width]) => width >= 820))('the house at %i x %i', ([width, height]) => {
    const house = cornersOf({
      ...roomOf('ceo'),
      right: floorSize.width,
      front: floorSize.depth,
    });
    const free = freeOf(width, height);
    for (const view of views)
      for (const level of ['overview', 'floor'] as const) {
        const lens = shotOf(view, { level }, free, nothing);
        expect(outside(free, lens, house), `${view} ${level}`).toBe(0);
      }
  });
});

test('the_solid_places_are_the_places_of_the_look', () => {
  const free = freeOf(1920, 1080);
  expect(shotOf('solid', { level: 'overview' }, free, nothing)).toEqual({
    x: 17.4,
    y: 0,
    z: 16.6,
    distance: 80,
    azimuth: 0.62,
    polar: 0.92,
    spread: wide,
  });
  expect(shotOf('solid', { level: 'floor' }, free, nothing)).toEqual(
    shotOf('solid', { level: 'overview' }, free, nothing),
  );
  const dev = roomOf('dev');
  const room = shotOf('solid', { level: 'room', room: 'dev' }, free, { room: dev, figure: null });
  expect(room).toMatchObject({ x: 7.5, y: 0.5, z: 15.7, azimuth: 0.5, polar: 0.95 });
  // the near corner of this room would be cut off by a hair
  expect(room.distance / (7 + 13.4 * 1.9)).toBeGreaterThanOrEqual(1);
  expect(room.distance / (7 + 13.4 * 1.9)).toBeLessThan(1.03);
  const ceo = shotOf('solid', { level: 'room', room: 'ceo' }, free, {
    room: roomOf('ceo'),
    figure: null,
  });
  expect(ceo.distance).toBeCloseTo(7 + 7 * 1.9, 9);
});

test('a_slim_window_steps_back', () => {
  const lens = shotOf('solid', { level: 'overview' }, freeOf(900, 900), nothing);
  expect(lens.distance).toBeCloseTo(120, 9);
});

test('a_person_is_seen_from_the_side_they_face', () => {
  const at = { room: null, figure };
  const person = { level: 'person', person: 'x' } as const;
  const free = freeOf(1440, 900);
  expect(shotOf('solid', person, free, at)).toMatchObject({
    x: 4,
    y: expect.closeTo(0.92),
    z: 12,
    distance: 7.2,
    azimuth: 0.5,
    polar: 1.22,
  });
  const dots = shotOf('dots', person, free, at);
  expect(dots.distance * dots.spread).toBeCloseTo(6.4 * wide, 9);
  expect(dots).toMatchObject({ azimuth: 0.42, polar: 1.02 });
});

test('dots_measure_their_places_in_metres', () => {
  const free = freeOf(1440, 900);
  const lens = shotOf('dots', { level: 'floor' }, free, nothing);
  const zoom = 900 / (2 * lens.spread * lens.distance);
  expect(zoom).toBeCloseTo(Math.min(1370 / 34.6, 730 / 27), 9);
});

test('a_narrow_window_fits_by_width_and_stays_in_range', () => {
  const free = freeOf(390, 844);
  const lens = shotOf('dots', { level: 'room', room: 'ceo' }, free, {
    room: roomOf('ceo'),
    figure: null,
  });
  expect(844 / (2 * lens.spread * lens.distance)).toBeCloseTo(320 / 7.6, 9);
  const house = shotOf('dots', { level: 'overview' }, free, nothing);
  expect(844 / (2 * house.spread * house.distance)).toBeCloseTo(320 / 46, 9);
});

test('a_place_without_its_room_or_person_is_the_overview', () => {
  const free = freeOf(1440, 900);
  const overview = shotOf('solid', { level: 'overview' }, free, nothing);
  expect(shotOf('solid', { level: 'person', person: 'gone' }, free, nothing)).toEqual(overview);
  expect(shotOf('solid', { level: 'walk' }, free, nothing)).toEqual(overview);
});

// ten rows, distances as the solid lens measures them
test('every_row_of_the_table_of_places', () => {
  const free = freeOf(1440, 900);
  const fit = (width: number, height: number) =>
    900 / (2 * wide * Math.min(1370 / width, 730 / height));
  const rooms = { ceo: roomOf('ceo'), dev: roomOf('dev') };
  const person = { level: 'person', person: 'x' } as const;
  const walk = { level: 'walk' } as const;
  const ceoRoom = { level: 'room', room: 'ceo' } as const;
  const devRoom = { level: 'room', room: 'dev' } as const;
  const rows = [
    ['solid', { level: 'overview' }, null, [17.4, 0, 16.6, 80, 0.62, 0.92]],
    ['solid', { level: 'floor' }, null, [17.4, 0, 16.6, 80, 0.62, 0.92]],
    ['solid', ceoRoom, rooms.ceo, [3.5, 0.5, 3.5, 7 + 7 * 1.9, 0.5, 0.95]],
    ['solid', person, null, [4, 0.92, 12, 7.2, 0.5, 1.22]],
    ['solid', walk, null, [4, 1.15, 12, 11.5, 0.62, 1.1]],
    ['dots', { level: 'overview' }, null, [17.6, 0, 17.6, fit(46, 31), 0.785, 0.97]],
    ['dots', { level: 'floor' }, null, [17, 0, 14.4, fit(34.6, 27), 0, 0.64]],
    ['dots', ceoRoom, rooms.ceo, [3.5, 1.04, 3.5, fit(7.6, 7 * 0.69 + 2.6 * 0.75), 0, 0.82]],
    ['dots', devRoom, rooms.dev, [7.5, 0.44, 15.7, fit(15.6, 13.4 * 0.69 + 1.1 * 0.75), 0, 0.82]],
    ['dots', person, null, [4, 0.92, 12, 6.4, 0.42, 1.02]],
    ['dots', walk, null, [4, 1.15, 12, 17, 0.42, 0.88]],
  ] as const;
  for (const [view, place, room, numbers] of rows) {
    const lens = shotOf(view, place, free, { room, figure });
    const { x, y, z, distance, spread, azimuth, polar } = lens;
    const seen = [x, y, z, (distance * spread) / wide, azimuth, polar];
    seen.forEach((value, at) =>
      expect(value, `${view} ${place.level} ${at}`).toBeCloseTo(numbers[at]!, 9),
    );
    expect(spread).toBe(spreads[view]);
  }
});

test('below_820_the_header_is_not_left_out', () => {
  const zoom = (width: number) => {
    const lens = shotOf('dots', { level: 'floor' }, freeOf(width, 600), nothing);
    return 600 / (2 * lens.spread * lens.distance);
  };
  expect(zoom(820)).toBeCloseTo(430 / 27, 9);
  expect(zoom(819)).toBeCloseTo(749 / 34.6, 9);
});

// a phone shows the whole house in the dots, on both sides
test.for([
  [390, 844],
  [360, 780],
  [620, 900],
] as const)('the_dotted_house_fits_a_window_of_%i_x_%i', ([width, height]) => {
  const house = cornersOf({ ...roomOf('ceo'), right: floorSize.width, front: floorSize.depth });
  const free = freeOf(width, height);
  for (const level of ['overview', 'floor'] as const) {
    const lens = shotOf('dots', { level }, free, nothing);
    expect(outside(free, lens, house), level).toBe(0);
  }
});

test('a_phone_on_its_side_gives_the_dotted_floor_its_whole_height', () => {
  const lens = shotOf('dots', { level: 'floor' }, freeOf(844, 390), nothing);
  const zoom = 390 / (2 * lens.spread * lens.distance);
  expect(zoom).toBeCloseTo(390 / 27, 9);
});
