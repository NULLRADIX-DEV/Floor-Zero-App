import { describe, expect, it } from 'vitest';
import type { PieceKind } from '../src/office/floor/pieces';
import { buildersFrom } from '../src/office/scene/workshop';
import {
  build,
  mockupTriangles,
  partsOf,
  plan,
  trianglesOfKind,
  vertices,
} from './support/officePieces';

const modules = import.meta.glob<{ default: unknown }>(
  '../src/office/scene/pieces/{sofa,armchair,beanbag,roundTable,stool,radio,floorLamp,rack,serverTray,ladder,memoryTree}.ts',
  { eager: true },
);
const builders = buildersFrom(modules);

const kinds: readonly PieceKind[] = [
  'sofa',
  'armchair',
  'beanbag',
  'roundTable',
  'stool',
  'radio',
  'floorLamp',
  'rack',
  'serverTray',
  'ladder',
  'memoryTree',
];

describe('pieces of the pause room, the archive and the servers', () => {
  it('every_pause_kind_builds', () => {
    for (const kind of kinds) {
      const office = build(kind, builders);
      expect(office.missing, kind).toEqual([]);
      for (const part of partsOf(office)) {
        expect(vertices(part).length, kind).toBeGreaterThan(0);
      }
    }
  });

  it('rack_reports_its_lamps', () => {
    const { leds } = build('rack', builders).standing;
    const racks = plan('rack');
    expect(leds.length % 3).toBe(0);
    expect(leds.length / 3).toBeGreaterThan(racks.length * 10);
    for (let index = 0; index < leds.length; index += 3) {
      const near = racks.some(
        (rack) =>
          Math.abs(leds[index]! - rack.x) < 0.3 &&
          Math.abs(leds[index + 2]! - rack.z - 0.42) < 0.01,
      );
      expect(near).toBe(true);
    }
  });

  it('tree_reports_tips_and_branches', () => {
    const { tips, branches } = build('memoryTree', builders).standing;
    // four forks into 4, 3, 3 and 2
    expect(tips.length / 3).toBe(72);
    expect(branches.length / 6).toBe(1 + 4 + 12 + 36 + 72);
    expect(branches[1]).toBeCloseTo(0.1);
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
