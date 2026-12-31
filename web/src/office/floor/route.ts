import { rounded } from './arcs';
import { cornersOf } from './corners';
import { cellAt, cellCentre, open } from './grid';
import { keepRight } from './lane';
import { distance, evenly, travelled } from './points';
import { search } from './search';
import type { Point } from './shapes';

export interface Route {
  length: number;
  at(distance: number): { x: number; z: number; yaw: number };
}

const step = 0.1;

// there and back share this line, so right is on opposite sides of it
function middle(from: Point, to: Point): Point[] | null {
  const turned = from.x > to.x || (from.x === to.x && from.z > to.z);
  const [first, last] = turned ? [to, from] : [from, to];
  const path = search(cellAt(first.x, first.z), cellAt(last.x, last.z));
  if (!path) return null;
  const corners = cornersOf([first, ...path.map(cellCentre), last]);
  return turned ? corners.reverse() : corners;
}

function walked(line: readonly Point[]): Route {
  const length = travelled(line).at(-1)!;
  const points = length > 0 ? evenly(line, step) : [line[0]!, line[0]!];
  const last = points.length - 1;
  const headings = points.map((_, index) => {
    const a = points[Math.max(0, index - 1)]!;
    const b = points[Math.min(last, index + 1)]!;
    return Math.atan2(b.x - a.x, b.z - a.z);
  });

  return {
    length,
    at(wanted) {
      const along = length > 0 ? (Math.min(length, Math.max(0, wanted)) / length) * last : 0;
      const low = Math.min(last - 1, Math.floor(along));
      const part = along - low;
      const [a, b] = [points[low]!, points[low + 1]!];
      const bend = headings[low + 1]! - headings[low]!;
      return {
        x: a.x + (b.x - a.x) * part,
        z: a.z + (b.z - a.z) * part,
        yaw: headings[low]! + Math.atan2(Math.sin(bend), Math.cos(bend)) * part,
      };
    },
  };
}

export function route(from: Point, to: Point): Route | null {
  if (!open(from.x, from.z) || !open(to.x, to.z)) return null;
  if (distance(from, to) === 0) return walked([from]);
  const corners = middle(from, to);
  return corners && walked(rounded(keepRight(corners)));
}
