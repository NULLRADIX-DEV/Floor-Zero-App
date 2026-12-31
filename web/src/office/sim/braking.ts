import { pace } from '../../motion/pace';
import { openByHand } from '../floor/grid';
import type { Point } from '../floor/shapes';

const stride = 0.3; // metres between two looks, thinner than any furniture
const halvings = 4; // of the look that is blocked, to find where
const least = 0.005; // metres, a shorter way is no way

const wayFrom = (speed: number): number => speed ** 2 / (2 * pace.brake) + speed / pace.brakeRate;

// the other way round: the speed that ends softly within that way
const speedWithin = (way: number): number => {
  const soft = pace.brake / pace.brakeRate;
  return Math.sqrt(soft ** 2 + 2 * pace.brake * way) - soft;
};

const slower = (fast: number, way: number): number =>
  Math.sign(fast) * Math.min(Math.abs(fast), speedWithin(way));

// part of a step along x or z that is free
function freePart(from: Point, x: number, z: number): number {
  let free = 0;
  if (Math.abs(x + z) < least) return free;
  for (let part = 0.5, left = halvings; left > 0; part /= 2, left -= 1)
    if (openByHand(from, { x: from.x + x * (free + part), z: from.z + z * (free + part) }))
      free += part;
  return free;
}

// looks ahead as far as he needs to stop, x and z keep only the speed they can still lose there
export function brake(at: Point, fast: Point): void {
  const { x: fastX, z: fastZ } = fast;
  const speed = Math.hypot(fastX, fastZ);
  const way = wayFrom(speed);
  if (way < least) return;
  const looks = Math.ceil(way / stride);
  const from = { x: at.x, z: at.z };
  let stepX = (fastX / speed) * (way / looks);
  let stepZ = (fastZ / speed) * (way / looks);
  for (let look = 0; look < looks && (stepX !== 0 || stepZ !== 0); look += 1) {
    if (openByHand(from, { x: from.x + stepX, z: from.z + stepZ })) {
      from.x += stepX;
      from.z += stepZ;
      continue;
    }
    if (stepX !== 0 && !openByHand(from, { x: from.x + stepX, z: from.z })) {
      from.x += stepX * freePart(from, stepX, 0);
      fast.x = slower(fastX, Math.abs(from.x - at.x));
      stepX = 0;
    }
    from.x += stepX;
    if (stepZ !== 0 && !openByHand(from, { x: from.x, z: from.z + stepZ })) {
      from.z += stepZ * freePart(from, 0, stepZ);
      fast.z = slower(fastZ, Math.abs(from.z - at.z));
      stepZ = 0;
    }
    from.z += stepZ;
  }
}
