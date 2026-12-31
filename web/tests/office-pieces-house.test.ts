import { describe, expect, it } from 'vitest';
import { pieces, type Gap, type Piece, type PieceKind } from '../src/office/floor/pieces';
import type { Part } from '../src/office/scene/kit';
import { unpack } from '../src/office/scene/packed';
import { furnish, installed } from '../src/office/scene/workshop';
import { build, mockupTriangles, trianglesOfKind } from './support/officePieces';

const kinds = [
  'wall',
  'facade',
  'slab',
  'tube',
  'pendant',
  'planningTable',
  'planBoard',
  'numberBoard',
] as const satisfies readonly PieceKind[];

const standingOf = (list: readonly Piece[]): Part => furnish(list, installed()).standing;

const wallWith = (low: boolean, gaps: readonly Gap[] = [[1, 2]]): Part =>
  standingOf([{ kind: 'wall', x: 0, z: 0, yaw: 0, length: 4, gaps, low }]);

interface Triangle {
  xs: number[];
  ys: number[];
}

function trianglesOf(part: Part): Triangle[] {
  return part.meshes.flatMap((mesh) => {
    const geometry = unpack(mesh.geometry);
    const at = geometry.getAttribute('position');
    const index = geometry.getIndex()!;
    return Array.from({ length: index.count / 3 }, (_, face) => {
      const corners = [0, 1, 2].map((corner) => index.getX(face * 3 + corner));
      return { xs: corners.map((i) => at.getX(i)), ys: corners.map((i) => at.getY(i)) };
    });
  });
}

const inside = (triangle: Triangle, from: number, to: number) =>
  Math.min(...triangle.xs) < to && Math.max(...triangle.xs) > from;

const top = (part: Part) => Math.max(...trianglesOf(part).flatMap((triangle) => triangle.ys));

const finishes = (part: Part) => part.meshes.map((mesh) => mesh.finish);

describe('house pieces', () => {
  it('wall_leaves_its_doors_open', () => {
    const lowTriangles = trianglesOf(wallWith(true));
    expect(lowTriangles.filter((triangle) => inside(triangle, 1.001, 1.999))).toEqual([]);
    // the leaf of a tall door swings from its left jamb and leaves the rest of the gap free
    const belowHead = trianglesOf(wallWith(false)).filter((t) => Math.min(...t.ys) < 2.2);
    expect(belowHead.filter((triangle) => inside(triangle, 1.45, 1.949))).toEqual([]);
    expect(belowHead.some((triangle) => inside(triangle, 1.1, 1.3))).toBe(true);
  });

  it('low_wall_has_no_glass', () => {
    expect(finishes(wallWith(true))).not.toContain('glass');
    expect(top(wallWith(true))).toBeCloseTo(1.055);
    expect(finishes(wallWith(false))).toContain('glass');
    expect(top(wallWith(false))).toBeGreaterThan(2.25);
  });

  it('facade_has_a_window_per_field', () => {
    for (const length of [34, 30, 5]) {
      const part = standingOf([{ kind: 'facade', x: 0, z: 0, yaw: 0, length }]);
      const glass = part.meshes.filter((mesh) => mesh.finish === 'glass');
      const panes = glass.reduce((sum, m) => sum + unpack(m.geometry).getIndex()!.count / 6, 0);
      expect(panes).toBe(Math.round(length / 1.7));
    }
  });

  it('ceiling_light_stays_in_its_room', () => {
    const lamps = pieces.filter((piece) => 'clip' in piece && piece.kind !== 'softbox');
    expect(lamps.length).toBeGreaterThan(0);
    for (const lamp of lamps) {
      const { lights } = standingOf([lamp]);
      const clip = (lamp as Extract<Piece, { kind: 'tube' }>).clip;
      expect(lights).toHaveLength(1);
      const [light] = lights;
      expect(light).toMatchObject({ channel: 'ceiling', clip });
      expect(light!.x).toBeGreaterThanOrEqual(clip.left);
      expect(light!.x).toBeLessThanOrEqual(clip.right);
      expect(light!.z).toBeGreaterThanOrEqual(clip.back);
      expect(light!.z).toBeLessThanOrEqual(clip.front);
    }
  });

  it('every_house_kind_builds', () => {
    for (const kind of kinds) {
      const { standing, missing } = build(kind, installed());
      expect(missing, kind).toEqual([]);
      expect(standing.meshes.length, kind).toBeGreaterThan(0);
    }
  });

  it('same_place_gives_the_same_piece', () => {
    for (const kind of kinds)
      expect(build(kind, installed()).standing, kind).toEqual(build(kind, installed()).standing);
  });

  it('triangles_stay_below_the_mockup', () => {
    for (const kind of kinds) {
      const count = trianglesOfKind(build(kind, installed()));
      expect(count, kind).toBeGreaterThan(0);
      expect(count, kind).toBeLessThanOrEqual(mockupTriangles[kind]);
    }
  });
});
