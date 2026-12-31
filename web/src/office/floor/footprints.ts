import { between, pieceKey, randomOf } from '../random';
import { local } from './local';
import type { Gap, Piece } from './pieces';
import type { Point } from './shapes';

export interface Footprint {
  x: number;
  z: number;
  width: number;
  depth: number;
  yaw: number;
  shade: number;
  soft: number;
}

type Shade = (
  width: number,
  depth: number,
  shade?: number,
  soft?: number,
  across?: number,
  along?: number,
) => Footprint;

// negative inside the footprint
export function distanceTo({ x, z, width, depth, yaw }: Footprint, point: Point): number {
  const [cos, sin] = [Math.cos(yaw), Math.sin(yaw)];
  const across = Math.abs((point.x - x) * cos - (point.z - z) * sin) - width / 2;
  const along = Math.abs((point.x - x) * sin + (point.z - z) * cos) - depth / 2;
  return across < 0 && along < 0
    ? Math.max(across, along)
    : Math.hypot(Math.max(across, 0), Math.max(along, 0));
}

// the same draw as in the builder, which turns the piece by it
function chanceTurn(piece: Piece, skip: number, most: number): number {
  const random = randomOf(pieceKey(piece.kind, piece.x, piece.z));
  for (let drawn = 0; drawn < skip; drawn += 1) random();
  return between(random, 0, most);
}

function wallParts(length: number, gaps: readonly Gap[]) {
  const ends = [...gaps, [length, length] as const];
  return ends
    .map(([from], index) => [index === 0 ? 0 : ends[index - 1]![1], from] as const)
    .filter(([from, to]) => to - from > 0.05);
}

export function footprintsOf(piece: Piece): readonly Footprint[] {
  const print: Shade = (width, depth, shade = 0.7, soft = 0.22, across = 0, along = 0) => ({
    ...local(piece, across, along),
    width,
    depth,
    yaw: piece.yaw,
    shade,
    soft,
  });

  switch (piece.kind) {
    case 'wall':
      return wallParts(piece.length, piece.gaps).map(([from, to]) =>
        print(to - from, 0.1, 0.75, 0.5, (from + to) / 2),
      );
    case 'desk':
      return [print(1.6, 0.74, 0.62, 0.35)];
    case 'chair':
      return [print(0.5, 0.5, 0.55, 0.3)];
    case 'shelf':
      return [print(piece.width, 0.32, 0.7, 0.3)];
    case 'plant': {
      const side = 0.5 * piece.size;
      const turn = chanceTurn(piece, piece.leafByChance ? 1 : 0, Math.PI * 2);
      return [{ ...print(side, side, 0.7, 0.4), yaw: turn }];
    }
    case 'stool':
      return [{ ...print(0.3, 0.3, 0.5, 0.25), yaw: chanceTurn(piece, 0, 1) }];
    case 'planningTable':
      return [print(3.1, 1.25, 0.55, 0.6)];
    case 'numberBoard':
      return [print(3.4, 0.16, 0.5)];
    case 'phoneBooth':
      return [print(1.3, 1.2, 0.7, 0.4)];
    case 'taskWall':
      return [print(1.9, 0.5, 0.4)];
    case 'printer':
      return [print(0.9, 0.5)];
    case 'deviceShelf':
      return [print(2.2, 0.4)];
    case 'lockers':
      return [-0.78, -0.26, 0.26, 0.78].map((across) => print(0.5, 0.5, 0.7, 0.22, across));
    case 'softbox':
      return [print(0.7, 0.7, 0.35, 0.4)];
    case 'camera':
      return [print(0.6, 0.6, 0.3, 0.4)];
    case 'speaker':
      return [print(0.3, 0.3)];
    case 'bench':
      return [print(1.9, 0.4)];
    case 'waterCooler':
      return [print(0.4, 0.4)];
    case 'sofa':
      return [print(piece.width, 0.85, 0.8, 0.35)];
    case 'armchair':
      return [print(0.72, 0.7)];
    case 'beanbag':
      return [piece.size === 'small' ? print(0.7, 0.7, 0.75, 0.5) : print(0.9, 0.9, 0.8, 0.5)];
    case 'roundTable':
      return [print(piece.radius * 1.5, piece.radius * 1.5, 0.55, 0.5)];
    case 'kitchen':
      return [print(7.4, 0.62, 0.8, 0.4, 3.7), print(0.82, 0.7, 0.85, 0.35, 7.8, 0.02)];
    case 'island':
      return [print(3.4, 0.85, 0.75, 0.45)];
    case 'television':
      return [print(2.3, 0.42, 0.8, 0.35)];
    case 'pingPong':
      return [print(2.6, 1.4, 0.6, 0.5)];
    case 'arcade':
      return [print(0.72, 0.8, 0.8, 0.35)];
    case 'bagFrame':
      return [print(1, 0.6, 0.5, 0.4)];
    case 'radio':
      return [print(0.9, 0.4)];
    case 'floorLamp':
      return [print(0.35, 0.35)];
    case 'rack':
      return [print(0.62, 0.82, 0.8, 0.3)];
    case 'memoryTree':
      return [print(1.1, 1.1, 0.5, 0.7)];
    case 'facade':
    case 'slab':
    case 'tube':
    case 'pendant':
    case 'planBoard':
    case 'bag':
    case 'serverTray':
    case 'ladder':
      return [];
  }
}
