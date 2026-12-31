import { distanceTo, footprintsOf, type Footprint } from './footprints';
import { pieces } from './pieces';
import { floorSize } from './rooms';
import type { Point } from './shapes';

const cellSize = 0.25;
export const margin = 0.17;
const wallMargin = 0.3;
const reach = 9;
// clearance is only measured this far, further is free floor
const farthest = 0.8;
export const columns = floorSize.width / cellSize;
const lines = floorSize.depth / cellSize;
const corridor = { x: 2, z: 8 };

const clamp = (value: number, most: number) => Math.min(most, Math.max(0, value));
const columnOf = (x: number) => clamp(Math.floor(x / cellSize), columns - 1);
const lineOf = (z: number) => clamp(Math.floor(z / cellSize), lines - 1);
export const cellAt = (x: number, z: number): number => lineOf(z) * columns + columnOf(x);

export const cellCentre = (cell: number): Point => ({
  x: ((cell % columns) + 0.5) * cellSize,
  z: (Math.floor(cell / columns) + 0.5) * cellSize,
});

// the eight ways out of a cell, sides first
export const moves = [
  1,
  -1,
  columns,
  -columns,
  columns + 1,
  columns - 1,
  1 - columns,
  -1 - columns,
];

const sidesOf = (diagonal: number) => {
  const across = Math.abs(diagonal - columns) === 1 ? diagonal - columns : diagonal + columns;
  return [across, diagonal - across];
};

// calls back for every cell whose centre lies within the footprint grown by that much
function around(
  { x, z, width, depth, yaw }: Pick<Footprint, 'x' | 'z' | 'width' | 'depth' | 'yaw'>,
  grown: number,
  visit: (cell: number, across: number, along: number) => void,
): void {
  const [cos, sin] = [Math.cos(yaw), Math.sin(yaw)];
  const [halfWidth, halfDepth] = [width / 2 + grown, depth / 2 + grown];
  const spanX = Math.abs(cos) * halfWidth + Math.abs(sin) * halfDepth;
  const spanZ = Math.abs(sin) * halfWidth + Math.abs(cos) * halfDepth;
  for (let line = lineOf(z - spanZ); line <= lineOf(z + spanZ); line += 1) {
    for (let column = columnOf(x - spanX); column <= columnOf(x + spanX); column += 1) {
      const u = (column + 0.5) * cellSize - x;
      const v = (line + 0.5) * cellSize - z;
      const across = Math.abs(u * cos - v * sin) - width / 2;
      const along = Math.abs(u * sin + v * cos) - depth / 2;
      if (across < grown && along < grown) visit(line * columns + column, across, along);
    }
  }
}

const inside = ({ x, z }: Point) =>
  x >= wallMargin &&
  z >= wallMargin &&
  x <= floorSize.width - wallMargin &&
  z <= floorSize.depth - wallMargin;

function blockedBy(prints: readonly Footprint[]): Uint8Array {
  const blocked = new Uint8Array(columns * lines);
  for (const print of prints) around(print, margin, (cell) => (blocked[cell] = 1));
  return blocked;
}

// metres from each cell centre to the closest furniture or outer wall
function clearances(prints: readonly Footprint[]): Float32Array {
  const room = Float32Array.from({ length: columns * lines }, (_, cell) => {
    const { x, z } = cellCentre(cell);
    return Math.min(farthest, x, z, floorSize.width - x, floorSize.depth - z);
  });
  for (const print of prints) {
    around(print, farthest, (cell, across, along) => {
      const gap = across < 0 && along < 0 ? 0 : Math.hypot(Math.max(across, 0), Math.max(along, 0));
      if (gap < room[cell]!) room[cell] = gap;
    });
  }
  return room;
}

function reachable(blocked: Uint8Array): Uint8Array {
  const reached = new Uint8Array(columns * lines);
  const queue = [cellAt(corridor.x, corridor.z)];
  reached[queue[0]!] = 1;
  for (let head = 0; head < queue.length; head += 1) {
    for (const move of moves.slice(0, 4)) {
      const next = queue[head]! + move;
      // the wall margin keeps open cells off the edge, so no move wraps round
      if (reached[next] || blocked[next] || !inside(cellCentre(next))) continue;
      reached[next] = 1;
      queue.push(next);
    }
  }
  return reached;
}

// one bit per move that stays on open floor, a diagonal only past two open sides
function exitsOf(open: Uint8Array): Uint8Array {
  const needs = moves.map((move, index) => (index < 4 ? [move] : [move, ...sidesOf(move)]));
  return Uint8Array.from(open, (here, cell) => {
    if (!here) return 0;
    return needs.reduce(
      (exits, all, index) =>
        all.every((move) => open[cell + move] === 1) ? exits | (1 << index) : exits,
      0,
    );
  });
}

export function buildGrid() {
  const prints = pieces.flatMap(footprintsOf);
  const open = reachable(blockedBy(prints));
  return { open, exits: exitsOf(open), clearance: clearances(prints) };
}

const grid = buildGrid();

export const cellCount = grid.open.length;
const openCell = (cell: number): boolean => grid.open[cell] === 1;

// cells where somebody stands, only while a way round them is looked for
const occupied = new Uint8Array(grid.open.length);
export const occupiedCells: number[] = [];

export const open = (x: number, z: number): boolean => {
  if (!inside({ x, z })) return false;
  const cell = cellAt(x, z);
  return openCell(cell) && occupied[cell] === 0;
};

// runs with the floor closed that far round these points, less where an end of the way is nearer
export function keepingOff<T>(
  points: readonly Point[],
  reach: number,
  ends: readonly Point[],
  run: () => T,
): T {
  for (const { x, z } of points) {
    const far = Math.min(
      reach,
      ...ends.map((end) => Math.hypot(end.x - x, end.z - z) - cellSize / 2),
    );
    around({ x, z, width: 0, depth: 0, yaw: 0 }, reach, (cell) => {
      const centre = cellCentre(cell);
      if (Math.hypot(centre.x - x, centre.z - z) >= far) return;
      occupied[cell] = 1;
      occupiedCells.push(cell);
    });
  }
  try {
    return run();
  } finally {
    for (const cell of occupiedCells) occupied[cell] = 0;
    occupiedCells.length = 0;
  }
}

export const exitsFrom = (cell: number): number => grid.exits[cell]!;
export const cellClearance = (cell: number): number => grid.clearance[cell]!;

// between the four nearest cell centres
export function clearance(x: number, z: number): number {
  const u = clamp(x / cellSize - 0.5, columns - 1.001);
  const v = clamp(z / cellSize - 0.5, lines - 1.001);
  const [column, line] = [Math.floor(u), Math.floor(v)];
  const [right, down] = [u - column, v - line];
  const at = line * columns + column;
  const room = grid.clearance;
  const upper = room[at]! * (1 - right) + room[at + 1]! * right;
  const lower = room[at + columns]! * (1 - right) + room[at + columns + 1]! * right;
  return upper * (1 - down) + lower * down;
}

// leaves hang far over a pot, in half sides of a square per pot size
const leafReach = 0.7;
const plants = pieces.filter((piece) => piece.kind === 'plant');

const leafDepth = ({ x, z }: Point) =>
  plants.reduce(
    (deepest, plant) =>
      Math.max(
        deepest,
        plant.size * leafReach - Math.max(Math.abs(x - plant.x), Math.abs(z - plant.z)),
      ),
    0,
  );

// plants keep away by their leaves
const solid = pieces.filter((piece) => piece.kind !== 'plant').flatMap(footprintsOf);

// how far somebody stands closer to furniture than a body is wide
const pressed = (at: Point) =>
  solid.reduce((most, print) => Math.max(most, margin - distanceTo(print, at)), 0);

// a step by hand: never into leaves or furniture, but out of them from wherever somebody stands
export const openByHand = (from: Point, to: Point): boolean =>
  open(to.x, to.z) && leafDepth(to) <= leafDepth(from) && pressed(to) <= pressed(from);

export function nearestOpen(x: number, z: number): Point | null {
  if (open(x, z)) return { x, z };
  let best: Point | null = null;
  let distance = Infinity;
  for (let line = lineOf(z) - reach; line <= lineOf(z) + reach; line += 1) {
    for (let column = columnOf(x) - reach; column <= columnOf(x) + reach; column += 1) {
      if (column < 0 || column >= columns || line < 0 || line >= lines) continue;
      const cell = line * columns + column;
      if (!openCell(cell)) continue;
      const centre = cellCentre(cell);
      const length = Math.hypot(centre.x - x, centre.z - z);
      if (length < distance) [best, distance] = [centre, length];
    }
  }
  return best;
}
