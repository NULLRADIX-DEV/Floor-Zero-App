import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

const rim = [
  [0, 0],
  [0.15, 0],
  [0.2, 0.3],
  [0.215, 0.34],
  [0.19, 0.34],
  [0.18, 0.29],
  [0, 0.29],
] as const;

// pot with soil and pebbles
export function pot(kit: Kit, random: Random): void {
  kit.turned(rim, 0, 0, 0, 0.3, { sides: 24, edge: 0.4, crease: 50 });
  kit.cylinder(0, 0.285, 0, 0.178, 0.178, 0.012, 0.05, { edge: 0 });
  for (let index = 0; index < 9; index += 1) {
    const x = between(random, -0.12, 0.12);
    const z = between(random, -0.12, 0.12);
    const radius = between(random, 0.012, 0.022);
    kit.ball(x, 0.3, z, radius, between(random, 0.2, 0.5), { sides: 6, steps: 5 });
  }
}
