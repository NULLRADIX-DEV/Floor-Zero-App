import { pieces, type Piece, type PieceKind } from '../../src/office/floor/pieces';
import type { Part } from '../../src/office/scene/kit';
import { furnish, type Builders, type OfficeParts } from '../../src/office/scene/workshop';

export const plan = <K extends PieceKind>(kind: K) =>
  pieces.filter((piece): piece is Extract<Piece, { kind: K }> => piece.kind === kind);

export const build = (kind: PieceKind, builders: Builders): OfficeParts =>
  furnish(plan(kind), builders);

// a kind is either movable or part of the standing house
export const partsOf = ({ standing, movable }: OfficeParts): Part[] =>
  movable.length ? movable.map((moved) => moved.part) : [standing];

export const vertices = (part: Part): [number, number, number][] =>
  part.meshes.flatMap(({ geometry }) => {
    const { array } = geometry.attributes.find((attribute) => attribute.name === 'position')!;
    return Array.from({ length: array.length / 3 }, (_, i): [number, number, number] => [
      array[i * 3]!,
      array[i * 3 + 1]!,
      array[i * 3 + 2]!,
    ]);
  });

export function spanOf(part: Part) {
  const points = vertices(part);
  const along = (axis: number) => points.map((point) => point[axis]!);
  return {
    min: [0, 1, 2].map((axis) => Math.min(...along(axis))),
    max: [0, 1, 2].map((axis) => Math.max(...along(axis))),
  };
}

// every triangle once for the picture, once more if it casts a shadow, light cones once
export const drawnTriangles = (part: Part): number =>
  part.meshes.reduce((sum, { finish, small, geometry }) => {
    const casts = !small && finish !== 'glass' && finish !== 'glow';
    return sum + (geometry.index!.length / 3) * (casts ? 2 : 1);
  }, 0) + (part.cones ? part.cones.geometry.index!.length / 3 : 0);

export const trianglesOfKind = (office: OfficeParts): number =>
  partsOf(office).reduce((sum, part) => sum + drawnTriangles(part), 0);

// the approved mockup, counted the same way, all pieces of a kind together
export const mockupTriangles: Record<PieceKind, number> = {
  facade: 4384,
  slab: 72,
  wall: 4574,
  desk: 187520,
  chair: 198528,
  armchair: 9664,
  shelf: 64596,
  plant: 126544,
  sofa: 27528,
  pendant: 7196,
  planningTable: 1320,
  planBoard: 212,
  tube: 720,
  memoryTree: 14160,
  ladder: 432,
  rack: 62952,
  serverTray: 888,
  roundTable: 3012,
  beanbag: 7744,
  printer: 72,
  phoneBooth: 1766,
  taskWall: 226,
  deviceShelf: 312,
  lockers: 480,
  softbox: 236,
  camera: 880,
  speaker: 4248,
  kitchen: 26554,
  island: 3844,
  stool: 5376,
  television: 2488,
  pingPong: 528,
  arcade: 2192,
  bagFrame: 72,
  floorLamp: 152,
  radio: 684,
  numberBoard: 72,
  bench: 72,
  waterCooler: 196,
  bag: 2000,
};
