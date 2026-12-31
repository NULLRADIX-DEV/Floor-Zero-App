import { describe, expect, it } from 'vitest';
import type { PieceKind } from '../src/office/floor/pieces';
import { roomOf } from '../src/office/floor/rooms';
import { buildersFrom } from '../src/office/scene/workshop';
import {
  build,
  mockupTriangles,
  partsOf,
  spanOf,
  trianglesOfKind,
  vertices,
} from './support/officePieces';

const modules = import.meta.glob<{ default: unknown }>(
  '../src/office/scene/pieces/{kitchen,island,television,pingPong,arcade,bagFrame,bag}.ts',
  { eager: true },
);
const builders = buildersFrom(modules);

const kinds: readonly PieceKind[] = [
  'kitchen',
  'island',
  'television',
  'pingPong',
  'arcade',
  'bagFrame',
  'bag',
];

describe('pieces for cooking and playing', () => {
  it('every_game_kind_builds', () => {
    for (const kind of kinds) {
      const office = build(kind, builders);
      expect(office.missing, kind).toEqual([]);
      for (const part of partsOf(office)) {
        expect(vertices(part).length, kind).toBeGreaterThan(0);
      }
    }
  });

  it('bag_hangs_from_its_origin', () => {
    const [bag] = build('bag', builders).movable;
    expect(bag!.y).toBeCloseTo(1.98);
    const { min, max } = spanOf(bag!.part);
    expect(max[1]).toBeLessThan(0.01);
    expect(min[1]).toBeCloseTo(-1.05);
    for (const axis of [0, 2]) expect(min[axis]! + max[axis]!).toBeCloseTo(0);
  });

  it('arcade_has_a_screen', () => {
    const { screens, lights } = build('arcade', builders).standing;
    expect(screens.map(({ kind }) => kind)).toEqual(['game', 'game']);
    for (const screen of screens) {
      expect(screen.pitch).toBeCloseTo(-0.22);
      expect(screen.yaw).toBeCloseTo(-Math.PI / 2);
      expect(screen.owner).toBeNull();
    }
    expect(lights.map(({ channel }) => channel)).toEqual(['screen', 'screen']);
  });

  it('kitchen_fits_between_its_walls', () => {
    const room = roomOf('pause');
    const { min, max } = spanOf(build('kitchen', builders).standing);
    expect(min[0]).toBeGreaterThanOrEqual(room.left);
    expect(min[2]).toBeGreaterThanOrEqual(room.back);
    expect(max[0]).toBeLessThanOrEqual(room.right);
    expect(max[2]).toBeLessThanOrEqual(room.front);
  });

  it('same_place_gives_the_same_piece', () => {
    for (const kind of kinds) expect(build(kind, builders), kind).toEqual(build(kind, builders));
  });

  it('triangles_stay_below_the_mockup', () => {
    for (const kind of kinds) {
      const total = trianglesOfKind(build(kind, builders));
      expect(total, kind).toBeLessThanOrEqual(mockupTriangles[kind]);
    }
  });
});
