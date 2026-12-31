import { clearance, nearestOpen } from '../floor/grid';
import type { Point } from '../floor/shapes';

const keep = 0.5; // metres the CEO stays off somebody
const softly = 4; // per second, how early he gives way
const slides = 0.8; // of what he loses goes round them
const pastAt = 0.65; // metres beside somebody where one gets past
const wallRoom = 0.4; // metres to furniture that takes

export interface Somebody extends Point {
  readonly seatedDown: boolean;
}

// turns the speed of somebody steered by hand round the people in the way
export function passRound(at: Point, fast: Point, others: readonly Somebody[]): void {
  for (const other of others) {
    if (other === at || other.seatedDown) continue;
    const x = other.x - at.x;
    const z = other.z - at.z;
    const away = Math.hypot(x, z);
    if (away === 0 || away > 2) continue;
    const towards = (fast.x * x + fast.z * z) / away;
    const lost = towards - Math.max(0, (away - keep) * softly);
    if (lost <= 0) continue;
    // past them on the side he is on already, to the right when head on
    const acrossX = (-z / away) * pastAt;
    const acrossZ = (x / away) * pastAt;
    let side = (x * fast.z - z * fast.x) / away < -0.01 ? -1 : 1;
    const room = (to: number) => clearance(other.x + acrossX * to, other.z + acrossZ * to);
    if (room(side) < wallRoom && room(-side) > room(side)) side = -side;
    fast.x += (-x * lost - z * side * lost * slides) / away;
    fast.z += (-z * lost + x * side * lost * slides) / away;
  }
}

// a free place next to somebody who stands where one wants to go
export function besides(goal: Point, others: readonly Somebody[]): Point {
  let at = goal;
  for (const other of others) {
    const away = Math.hypot(at.x - other.x, at.z - other.z);
    if (away >= keep + 0.05) continue;
    const [x, z] = away === 0 ? [0, 1] : [(at.x - other.x) / away, (at.z - other.z) / away];
    at = nearestOpen(other.x + x * (keep + 0.1), other.z + z * (keep + 0.1)) ?? at;
  }
  return at;
}
