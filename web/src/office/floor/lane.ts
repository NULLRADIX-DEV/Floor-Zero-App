import { clearance, open } from './grid';
import { distance, mix } from './points';
import type { Point } from './shapes';

const lanes = [0.2, 0.15, 0.1, 0.05];
// room to furniture somebody keeps when stepping to the right
const room = 0.22;
const sample = 0.2;
// metres at both ends over which somebody steps out to the lane
const stepOut = 0.8;
const mostAside = 0.3;

interface Side {
  x: number;
  z: number;
  lane: number;
}

// is the piece from a to b still walkable that far to the right
function fits(a: Point, b: Point, right: Point, lane: number): boolean {
  const steps = Math.ceil(distance(a, b) / sample);
  for (let step = 0; step <= steps; step += 1) {
    const point = mix(a, b, step / steps);
    const [x, z] = [point.x + right.x * lane, point.z + right.z * lane];
    if (!open(x, z) || clearance(x, z) < Math.min(room, clearance(point.x, point.z))) return false;
  }
  return true;
}

// the right hand side of a straight piece and how far it may move there
function sideOf(a: Point, b: Point): Side {
  const length = distance(a, b) || 1;
  const right = { x: -(b.z - a.z) / length, z: (b.x - a.x) / length };
  return { ...right, lane: lanes.find((lane) => fits(a, b, right, lane)) ?? 0 };
}

function steppingOut(corners: readonly Point[]): Point[] {
  const points = [...corners];
  const [first, second] = [points[0]!, points[1]!];
  if (distance(first, second) > 2 * stepOut)
    points.splice(1, 0, mix(first, second, stepOut / distance(first, second)));
  const [last, before] = [points.at(-1)!, points.at(-2)!];
  if (distance(last, before) > 2 * stepOut)
    points.splice(-1, 0, mix(last, before, stepOut / distance(last, before)));
  return points;
}

// where the two moved pieces meet again
function moved(corner: Point, into: Side, out: Side): Point {
  const cross = into.x * out.z - into.z * out.x;
  let aside =
    Math.abs(cross) < 0.1
      ? {
          x: (into.x * into.lane + out.x * out.lane) / 2,
          z: (into.z * into.lane + out.z * out.lane) / 2,
        }
      : {
          x: (into.lane * out.z - out.lane * into.z) / cross,
          z: (out.lane * into.x - into.lane * out.x) / cross,
        };
  const far = Math.hypot(aside.x, aside.z);
  if (far > mostAside) aside = { x: (aside.x * mostAside) / far, z: (aside.z * mostAside) / far };
  return { x: corner.x + aside.x, z: corner.z + aside.z };
}

// the corners moved to the right hand side, the two ends stay
export function keepRight(corners: readonly Point[]): Point[] {
  const points = steppingOut(corners);
  const sides = points.slice(1).map((point, index) => sideOf(points[index]!, point));
  return points.map((point, index) => {
    if (index === 0 || index === points.length - 1) return point;
    const next = moved(point, sides[index - 1]!, sides[index]!);
    return open(next.x, next.z) ? next : point;
  });
}
