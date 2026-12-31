import { describe, expect, it } from 'vitest';
import type { Piece } from '../src/office/floor/pieces';
import { Kit, type Part } from '../src/office/scene/kit';
import { blades } from '../src/office/scene/parts/plant/blades';
import chair from '../src/office/scene/pieces/chair';
import desk from '../src/office/scene/pieces/desk';
import plant from '../src/office/scene/pieces/plant';
import shelf from '../src/office/scene/pieces/shelf';
import { furnish } from '../src/office/scene/workshop';
import type { Random } from '../src/office/random';
import {
  build,
  drawnTriangles,
  mockupTriangles,
  plan,
  trianglesOfKind,
  vertices,
} from './support/officePieces';

const builders = { desk, chair, shelf, plant };

const deskOf = (id: string) => plan('desk').find((piece) => piece.id === id)!;

function drawn(piece: Piece, random: Random = () => 0.5): Part {
  const kit = new Kit();
  const build = builders[piece.kind as keyof typeof builders] as (
    kit: Kit,
    piece: Piece,
    random: Random,
  ) => void;
  build(kit, piece, random);
  return kit.finish();
}

describe('pieces of a workplace', () => {
  it('desk_has_its_screens_and_lamp', () => {
    const piece = deskOf('allrounder');
    const part = drawn(piece);
    expect(part.screens.map((screen) => screen.kind)).toEqual(['editor', 'website']);
    expect(part.screens.every((screen) => screen.owner === 'allrounder')).toBe(true);
    expect(part.lights.map((light) => light.channel)).toEqual(['lamp', 'screen']);
    expect(part.cones).not.toBeNull();
  });

  it('unused_desk_has_no_personal_things', () => {
    const count = (piece: ReturnType<typeof deskOf>, chance: number) =>
      vertices(drawn(piece, () => chance)).length;
    const unused = deskOf('dev-11');
    expect(count(unused, 0.99)).toBe(count(unused, 0));
    expect(count({ ...unused, used: true }, 0.99)).toBeGreaterThan(count(unused, 0.99));
  });

  it('lamp_belongs_to_the_desk', () => {
    const part = drawn(deskOf('cto'));
    expect(part.cones!.spans.map((span) => span.owner)).toEqual(['cto']);
    expect(part.lights.map((light) => light.owner)).toEqual(['cto', 'cto']);
  });

  it('chair_stands_on_its_own_origin', () => {
    const piece = plan('chair')[0]!;
    const { movable, standing } = furnish([piece], builders);
    expect(standing.meshes).toHaveLength(0);
    expect(movable[0]).toMatchObject({ id: piece.id, x: piece.x, y: 0, z: piece.z });
    const points = vertices(movable[0]!.part);
    const range = (axis: number) => points.map((point) => point[axis]!);
    expect(Math.min(...range(1))).toBeCloseTo(0, 1);
    expect(Math.min(...range(0))).toBeGreaterThan(-0.4);
    expect(Math.max(...range(0))).toBeLessThan(0.4);
  });

  it('full_shelf_has_no_gaps', () => {
    const piece = plan('shelf').find((one) => one.full)!;
    const rightmost = (full: boolean) => {
      const part = drawn({ ...piece, full }, () => 0.99);
      const books = vertices(part).filter(([, y, z]) => y! > 0.1 && y! < 0.4 && z! > 0.05);
      return books.length;
    };
    // a high chance leaves gaps everywhere, except in a full shelf
    expect(rightmost(false)).toBe(0);
    expect(rightmost(true)).toBeGreaterThan(0);
  });

  it('each_leaf_kind_differs', () => {
    const piece = plan('plant')[0]!;
    const counts = (['blades', 'split', 'tree'] as const).map((leaf) =>
      drawnTriangles(drawn({ ...piece, leaf })),
    );
    expect(new Set(counts).size).toBe(3);
  });

  it('blades_bend_with_the_square_of_their_length', () => {
    const kit = new Kit();
    blades(kit, () => 0.5);
    const heights = vertices(kit.finish()).map((point) => point[1]!);
    const along = 5 / 9;
    const expected = 0.29 + 0.8 * (along - 0.28 * along ** 2 * 0.55);
    expect(Math.min(...heights.map((height) => Math.abs(height - expected)))).toBeLessThan(1e-4);
  });

  it('same_place_gives_the_same_piece', () => {
    for (const kind of ['desk', 'shelf', 'plant'] as const) {
      const piece = plan(kind)[0]!;
      expect(vertices(furnish([piece], builders).standing)).toEqual(
        vertices(furnish([piece], builders).standing),
      );
    }
  });

  it('triangles_stay_below_the_mockup', () => {
    for (const kind of ['desk', 'chair', 'shelf', 'plant'] as const) {
      const count = trianglesOfKind(build(kind, builders));
      expect(count, kind).toBeGreaterThan(mockupTriangles[kind] * 0.5);
      expect(count, kind).toBeLessThanOrEqual(mockupTriangles[kind] * 1.05);
    }
  });
});
