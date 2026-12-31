import { describe, expect, it } from 'vitest';
import { footprintsOf } from '../src/office/floor/footprints';
import { buildGrid, cellCentre, nearestOpen, open } from '../src/office/floor/grid';
import { pieces, type Piece, type PieceKind } from '../src/office/floor/pieces';
import { floorSize, roomAt } from '../src/office/floor/rooms';
import { seatOf, seats } from '../src/office/floor/seats';
import { archiveSpots, behind, pauseSpots, planningSpots } from '../src/office/floor/spots';
import { distanceTo, overlap } from './support/officeGeometry';

const desks = pieces.filter((piece) => piece.kind === 'desk');

const cells = Array.from({ length: (floorSize.width * floorSize.depth) / 0.0625 }, (_, cell) =>
  cellCentre(cell),
);
const openCells = cells.filter((cell) => open(cell.x, cell.z));

const counts: Record<PieceKind, number> = {
  armchair: 2,
  arcade: 2,
  bag: 1,
  bagFrame: 1,
  beanbag: 4,
  bench: 1,
  camera: 1,
  chair: 48,
  desk: 39,
  deviceShelf: 1,
  facade: 2,
  floorLamp: 1,
  island: 1,
  kitchen: 1,
  ladder: 1,
  lockers: 1,
  memoryTree: 1,
  numberBoard: 1,
  pendant: 7,
  phoneBooth: 1,
  pingPong: 1,
  planBoard: 1,
  planningTable: 1,
  plant: 26,
  printer: 1,
  rack: 12,
  radio: 1,
  roundTable: 3,
  serverTray: 1,
  shelf: 12,
  slab: 1,
  sofa: 3,
  softbox: 1,
  speaker: 2,
  stool: 4,
  taskWall: 1,
  television: 1,
  tube: 20,
  wall: 19,
  waterCooler: 1,
};

// the first footprint of a kind that is at this place
const printAt = (kind: PieceKind, x: number, z: number) =>
  pieces
    .filter((piece) => piece.kind === kind)
    .flatMap(footprintsOf)
    .find((print) => Math.hypot(print.x - x, print.z - z) < 0.01);

const towards = (from: { x: number; z: number; yaw: number }, to: { x: number; z: number }) => {
  const [x, z] = [to.x - from.x, to.z - from.z];
  return (Math.sin(from.yaw) * x + Math.cos(from.yaw) * z) / Math.hypot(x, z);
};

describe('office floor', () => {
  it('every_piece_of_the_approved_look_stands_there', () => {
    const found: Partial<Record<PieceKind, number>> = {};
    for (const piece of pieces) found[piece.kind] = (found[piece.kind] ?? 0) + 1;

    expect(found).toEqual(counts);
    expect(pieces.length).toBe(229);
  });

  it('furniture_blocks_the_floor_it_stands_on', () => {
    for (const print of pieces.flatMap(footprintsOf))
      expect(open(print.x, print.z), `${print.x} ${print.z}`).toBe(false);
  });

  it('footprints_have_the_size_and_shade_of_the_look', () => {
    expect(printAt('desk', 18, 2.2)).toMatchObject({ width: 1.6, depth: 0.74, shade: 0.62 });
    expect(printAt('sofa', 27.6, 29.1)).toMatchObject({ width: 3, depth: 0.85, shade: 0.8 });
    expect(printAt('island', 15.2, 25.3)).toMatchObject({ width: 3.4, depth: 0.85, soft: 0.45 });
    expect(printAt('pingPong', 19.9, 27.1)).toMatchObject({ width: 2.6, depth: 1.4, shade: 0.6 });
    expect(printAt('printer', 6.2, 21.9)).toMatchObject({ width: 0.9, depth: 0.5, shade: 0.7 });
    expect(printAt('kitchen', 15.05, 22.86)).toMatchObject({ width: 7.4, depth: 0.62 });
  });

  it('doorways_are_wide_enough', () => {
    for (const wall of pieces.filter((piece) => piece.kind === 'wall'))
      for (const [from, to] of wall.gaps) expect(to - from).toBeGreaterThan(1.09);
  });

  it('floor_ends_before_the_outer_wall', () => {
    for (const { x, z } of openCells) {
      expect(Math.min(x, z, floorSize.width - x, floorSize.depth - z)).toBeGreaterThanOrEqual(0.3);
    }
    expect(open(0.2, 15)).toBe(false);
    expect(open(33.8, 8)).toBe(false);
  });

  it('room_edge_belongs_to_one_room', () => {
    expect(roomAt(7, 3)?.id).toBe('plan');
    expect(roomAt(3, 7)).toBeNull();
    expect(roomAt(3, 9)?.id).toBe('dev');
    expect(roomAt(34, 3)).toBeNull();
  });

  it('entries_of_a_desk_come_best_first', () => {
    const entries = seats.find((seat) => seat.id === 'lead-2')!.entries;

    expect(entries.map(({ x, z }) => [x.toFixed(2), z.toFixed(2)])).toEqual([
      ['16.40', '3.92'],
      ['15.20', '3.92'],
      ['15.80', '3.37'],
    ]);
  });

  it('standing_people_look_at_their_thing', () => {
    const things = {
      'table-tennis-1': { x: 19.9, z: 27.1 },
      'table-tennis-2': { x: 19.9, z: 27.1 },
      coffee: { x: 15.45, z: 22.86 },
      tea: { x: 14.1, z: 22.86 },
      arcade: { x: 33.4, z: 24.2 },
      'punching-bag': { x: 23.4, z: 24 },
      'bar-1': { x: 15.2, z: 25.3 },
      'bar-2': { x: 15.2, z: 25.3 },
      'archive-shelf-1': { x: 23.3, z: 0.42 },
      'archive-shelf-2': { x: 25.1, z: 0.42 },
      'archive-shelf-3': { x: 27.2, z: 0.42 },
      'archive-shelf-4': { x: 28.2, z: 3 },
      'plan-board': { x: 10.5, z: 0.3 },
    };
    const spots = [...pauseSpots, ...archiveSpots, ...planningSpots];

    for (const [id, thing] of Object.entries(things))
      expect(
        towards(
          spots.find((spot) => spot.id === id)!,
          thing,
        ),
        id,
      ).toBeGreaterThan(0.6);
  });

  it('somebody_behind_looks_at_the_screen', () => {
    for (const seat of seats.filter((one) => one.chair && !one.id.startsWith('planning'))) {
      const desk = desks.find((one) => one.id === seat.id)!;
      expect(towards(behind(seat), desk), seat.id).toBeGreaterThan(0.9);
      const gap = Math.min(...footprintsOf(desk).map((print) => distanceTo(print, behind(seat))));
      expect(gap, seat.id).toBeGreaterThan(0);
    }
  });

  it('no_open_floor_is_nearer_than_the_nearest', () => {
    for (let x = 1.1; x < 34; x += 2.3)
      for (let z = 1.1; z < 30; z += 2.3) {
        const found = nearestOpen(x, z)!;
        const distance = Math.hypot(found.x - x, found.z - z);
        const nearer = openCells.filter((c) => Math.hypot(c.x - x, c.z - z) < distance - 1e-9);
        if (!open(x, z)) expect(nearer, `${x} ${z}`).toEqual([]);
      }
  });

  it('every_room_holds_its_desks', () => {
    const ids: Record<string, string[]> = {};
    for (const desk of desks) (ids[roomAt(desk.x, desk.z)?.id ?? 'corridor'] ??= []).push(desk.id);
    const numbered = (room: string, ...numbers: number[]) => numbers.map((n) => `${room}-${n}`);

    expect(ids).toEqual({
      ceo: ['ceo'],
      lead: ['cto', ...numbered('lead', 2, 3, 4)],
      archive: ['archive-1'],
      dev: [
        'allrounder',
        'dev-2',
        'backend',
        'dev-4',
        'devops',
        'frontend',
        ...numbered('dev', 7, 8, 9, 10, 11, 12),
        'dev-manager',
      ],
      quality: ['quality-1', 'tester', 'logic-reviewer', ...numbered('quality', 4, 5)],
      media: numbered('media', 1, 2, 3, 4, 5),
      business: numbered('business', 1, 2, 3, 4),
      freelance: numbered('freelance', 1, 2, 3, 4, 5, 6),
    });
  });

  it('every_desk_has_its_chair', () => {
    const chairs = new Set(pieces.filter((piece) => piece.kind === 'chair').map((c) => c.id));
    expect(desks.filter((desk) => !chairs.has(desk.id))).toEqual([]);
  });

  it('no_two_pieces_stand_in_each_other', () => {
    // walls meet in corners, a chair nobody uses is pushed half under its desk
    const unused = new Set(desks.filter((desk) => !desk.used).map((desk) => desk.id));
    const wanted = (one: Piece, two: Piece) =>
      (one.kind === 'wall' && two.kind === 'wall') ||
      (one.kind === 'desk' && two.kind === 'chair' && one.id === two.id && unused.has(one.id));
    const all = pieces.flatMap((piece) => footprintsOf(piece).map((print) => ({ piece, print })));
    const clashes = all.flatMap((a, index) =>
      all
        .slice(index + 1)
        .filter((b) => a.piece !== b.piece && overlap(a.print, b.print))
        .map((b) => [a.piece, b.piece] as const)
        .filter(([one, two]) => !wanted(one, two))
        .map(([one, two]) => `${one.kind} ${one.x}/${one.z} - ${two.kind} ${two.x}/${two.z}`),
    );

    expect(clashes).toEqual([]);
  });

  it('eight_people_of_the_template_have_their_own_desk', () => {
    const template = [
      ['cto', 'lead'],
      ['dev-manager', 'dev'],
      ['allrounder', 'dev'],
      ['backend', 'dev'],
      ['devops', 'dev'],
      ['frontend', 'dev'],
      ['tester', 'quality'],
      ['logic-reviewer', 'quality'],
    ] as const;

    for (const [role, room] of template) {
      const seat = seatOf(role, room, new Set());
      expect(seat).toMatchObject({ id: role, room, chair: true });
    }
  });

  it('unknown_role_gets_a_free_desk_in_its_room', () => {
    const taken = new Set(['quality-1']);
    expect(seatOf('writer', 'quality', taken)?.id).toBe('tester');

    const quality = seats.filter((seat) => seat.room === 'quality');
    const full = new Set(quality.map((seat) => seat.id));
    expect(seatOf('writer', 'quality', full)?.room).not.toBe('quality');
    expect(seatOf('writer', 'quality', new Set(seats.map((seat) => seat.id)))).toBeNull();
    expect(seatOf('writer', 'ceo', new Set())?.id).not.toBe('ceo');
  });

  it('every_seat_has_an_open_entry', () => {
    for (const seat of seats) {
      expect(seat.entries.length, seat.id).toBeGreaterThanOrEqual(seat.chair ? 2 : 1);
      for (const entry of seat.entries) expect(open(entry.x, entry.z), seat.id).toBe(true);
    }
  });

  it('every_spot_stands_on_open_floor', () => {
    const desks = seats.filter((seat) => seat.chair);
    const standing = [...pauseSpots, ...archiveSpots, ...planningSpots, ...desks.map(behind)];

    for (const spot of standing) if (!spot.seat) expect(open(spot.x, spot.z), spot.id).toBe(true);
    expect([pauseSpots.length, archiveSpots.length, planningSpots.length]).toEqual([11, 4, 7]);
    const paired = pauseSpots.filter((spot) => spot.pair);
    for (const spot of paired)
      expect(paired.find((other) => other.id === spot.pair)?.pair).toBe(spot.id);
  });

  it('nearest_open_floor_is_beside_the_furniture', () => {
    const inCorridor = { x: 2, z: 8 };
    expect(nearestOpen(inCorridor.x, inCorridor.z)).toEqual(inCorridor);

    const beside = nearestOpen(10.5, 3.8)!;
    expect(open(beside.x, beside.z)).toBe(true);
    expect(Math.hypot(beside.x - 10.5, beside.z - 3.8)).toBeLessThan(2);
  });

  it('grid_is_built_in_time', () => {
    buildGrid();
    const times = Array.from({ length: 5 }, () => {
      const start = performance.now();
      buildGrid();
      return performance.now() - start;
    });

    expect(Math.min(...times)).toBeLessThan(15);
  });
});
