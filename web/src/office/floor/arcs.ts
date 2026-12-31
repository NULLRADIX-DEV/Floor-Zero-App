import { clearance, open } from './grid';
import { bendAt, distance, mix } from './points';
import type { Point } from './shapes';

const arcStep = 0.05;
// the room to furniture a rounded corner tries to keep
export const cornerRoom = 0.28;
const radii = [0.8, 0.65, 0.55, 0.45, 0.35, 0.25, 0.15];

interface Arc {
  points: Point[];
  radius: number;
}

// the circle that leaves the way in a and joins the way out of the corner
function arc(a: Point, corner: Point, b: Point, spare: readonly [number, number]): Arc | null {
  const [before, after] = [distance(a, corner), distance(corner, b)];
  const into = { x: (corner.x - a.x) / before, z: (corner.z - a.z) / before };
  const out = { x: (b.x - corner.x) / after, z: (b.z - corner.z) / after };
  const cross = into.x * out.z - into.z * out.x;
  const bend = Math.atan2(Math.abs(cross), into.x * out.x + into.z * out.z);
  if (bend < 0.02) return null;
  const half = Math.tan(bend / 2);
  const most = Math.min(before * spare[0], after * spare[1]) / half;
  const side = Math.sign(cross) || 1;
  const build = (radius: number): Arc => {
    const start = mix(corner, a, (radius * half) / before);
    const steps = Math.ceil((bend * radius) / arcStep);
    const points = Array.from({ length: steps + 1 }, (_, index) => {
      const angle = (bend * index) / steps;
      const [ahead, aside] = [radius * Math.sin(angle), side * radius * (1 - Math.cos(angle))];
      return {
        x: start.x + into.x * ahead - into.z * aside,
        z: start.z + into.z * ahead + into.x * aside,
      };
    });
    return { points, radius };
  };
  let roomy: Arc | undefined;
  for (const radius of radii) {
    if (radius >= most) continue;
    const one = build(radius);
    if (one.points.every((p) => open(p.x, p.z) && clearance(p.x, p.z) >= cornerRoom)) {
      roomy = one;
      break;
    }
  }
  if (roomy && roomy.radius >= 0.35) return roomy;
  const forced = build(Math.min(most, 0.35));
  return forced.points.every((p) => clearance(p.x, p.z) >= 0.1) ? forced : (roomy ?? forced);
}

// how much of each piece the arcs at its two ends may take, the sharper one gets more
function shares(corners: readonly Point[]): number[] {
  return corners.map((corner, index) =>
    Math.tan(bendAt(corners[index - 1], corner, corners[index + 1]) / 2),
  );
}

// straight pieces joined by arcs
export function rounded(corners: readonly Point[]): Point[] {
  const needs = shares(corners);
  const part = (own: number, other: number) =>
    needs[own]! > 0 ? needs[own]! / (needs[own]! + needs[other]!) : 0;
  const line = [corners[0]!];
  for (let index = 1; index < corners.length - 1; index += 1) {
    const spare = [part(index, index - 1), part(index, index + 1)] as const;
    const turn = arc(corners[index - 1]!, corners[index]!, corners[index + 1]!, spare);
    line.push(...(turn?.points ?? [corners[index]!]));
  }
  line.push(corners.at(-1)!);
  return line;
}
