import { describe, expect, it } from 'vitest';
import type { PieceKind } from '../src/office/floor/pieces';
import { buildersFrom } from '../src/office/scene/workshop';
import { build, mockupTriangles, trianglesOfKind } from './support/officePieces';

const modules = import.meta.glob<{ default: unknown }>(
  '../src/office/scene/pieces/{phoneBooth,taskWall,printer,deviceShelf,lockers,softbox,camera,speaker,bench,waterCooler}.ts',
  { eager: true },
);
const builders = buildersFrom(modules);

const kinds = [
  'phoneBooth',
  'taskWall',
  'printer',
  'deviceShelf',
  'lockers',
  'softbox',
  'camera',
  'speaker',
  'bench',
  'waterCooler',
] as const satisfies readonly PieceKind[];

const vertexData = (part: ReturnType<typeof build>['standing']) =>
  part.meshes.flatMap(({ geometry }) => geometry.attributes.map((attribute) => attribute.name));

describe('devices of the house', () => {
  it('task_wall_shows_no_words', () => {
    const { standing } = build('taskWall', builders);
    expect(standing.meshes.length).toBeGreaterThan(0);
    expect(standing.screens).toEqual([]);
    // no texture coordinates, so nothing can be written on the notes
    expect(new Set(vertexData(standing))).toEqual(new Set(['position', 'normal', 'color']));
  });

  it('every_device_kind_builds', () => {
    for (const kind of kinds) {
      const office = build(kind, builders);
      expect(office.missing, kind).toEqual([]);
      expect(trianglesOfKind(office), kind).toBeGreaterThan(0);
    }
  });

  it('same_place_gives_the_same_piece', () => {
    for (const kind of kinds) expect(build(kind, builders), kind).toEqual(build(kind, builders));
  });

  it('triangles_stay_below_the_mockup', () => {
    for (const kind of kinds) {
      const count = trianglesOfKind(build(kind, builders));
      expect(count, kind).toBeGreaterThan(0);
      expect(count, kind).toBeLessThanOrEqual(mockupTriangles[kind]);
    }
  });
});
