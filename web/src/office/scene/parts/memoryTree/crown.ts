import { between, type Random } from '../../../random';
import type { Kit, Vec3 } from '../../kit';

const trunk = { length: 0.72, radius: 0.055, forks: 4 };

const forksAt = (level: number) => (level > 3 ? 4 : level > 1 ? 3 : 2);

function unit([x, y, z]: Vec3): Vec3 {
  const length = Math.hypot(x, y, z);
  return [x / length, y / length, z / length];
}

// a branch and all that grows from its end, a tip where nothing does
function grow(
  kit: Kit,
  random: Random,
  from: Vec3,
  heading: Vec3,
  length: number,
  radius: number,
  level: number,
): void {
  const to: Vec3 = [
    from[0] + heading[0] * length,
    from[1] + heading[1] * length,
    from[2] + heading[2] * length,
  ];
  const bent = (axis: 0 | 1 | 2) => (from[axis] + to[axis]) / 2 + between(random, -0.03, 0.03);
  const middle: Vec3 = [bent(0), bent(1), bent(2)];
  kit.tube([from, middle, to], radius, 0.55, { sides: 6, steps: 5 });
  kit.branch(from, to);
  if (level === 0) {
    kit.tip(...to);
    return;
  }
  const count = forksAt(level);
  const start = random() * Math.PI * 2;
  for (let index = 0; index < count; index += 1) {
    const angle = start + (index / count) * Math.PI * 2 + between(random, -0.4, 0.4);
    const spread = between(random, 0.55, 0.95);
    const next = unit([
      heading[0] + Math.cos(angle) * spread,
      heading[1] * 0.85 + 0.14,
      heading[2] + Math.sin(angle) * spread,
    ]);
    const shorter = length * between(random, 0.66, 0.84);
    grow(kit, random, to, next, shorter, radius * 0.66, level - 1);
  }
}

export function crown(kit: Kit, random: Random): void {
  grow(kit, random, [0, 0.1, 0], [0, 1, 0], trunk.length, trunk.radius, trunk.forks);
}
