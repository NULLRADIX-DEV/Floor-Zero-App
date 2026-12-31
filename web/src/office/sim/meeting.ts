import type { Point } from '../floor/shapes';

export type Path = Point[];

export const apartAt = (one: Path, other: Path, moment: number): number =>
  Math.hypot(other[moment]!.x - one[moment]!.x, other[moment]!.z - one[moment]!.z);

const found = { distance: 0, time: 0, now: 0 };

// how close two paths come and when, both straight between their moments
export function nearest(one: Path, other: Path, times: readonly number[]): Readonly<typeof found> {
  let x = other[0]!.x - one[0]!.x;
  let z = other[0]!.z - one[0]!.z;
  let least = x * x + z * z;
  let time = 0;
  found.now = Math.sqrt(least);
  for (let moment = 1; moment < times.length; moment += 1) {
    const nextX = other[moment]!.x - one[moment]!.x;
    const nextZ = other[moment]!.z - one[moment]!.z;
    const wayX = nextX - x;
    const wayZ = nextZ - z;
    const long = wayX * wayX + wayZ * wayZ;
    const part = long === 0 ? 1 : Math.min(1, Math.max(0, -(x * wayX + z * wayZ) / long));
    const square = (x + wayX * part) ** 2 + (z + wayZ * part) ** 2;
    if (square < least) {
      least = square;
      time = times[moment - 1]! + (times[moment]! - times[moment - 1]!) * part;
    }
    x = nextX;
    z = nextZ;
  }
  found.distance = Math.sqrt(least);
  found.time = time;
  return found;
}
