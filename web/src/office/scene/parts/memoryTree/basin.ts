import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

const pebbles = 40;

export function basin(kit: Kit, random: Random): void {
  const bowl = [
    [0, 0],
    [0.62, 0],
    [0.66, 0.05],
    [0.62, 0.16],
    [0.55, 0.18],
    [0.5, 0.1],
    [0, 0.1],
  ] as const;
  kit.turned(bowl, 0, 0, 0, 0.3, { finish: 'gloss', sides: 40, edge: 0.8 });
  for (let index = 0; index < pebbles; index += 1) {
    const angle = random() * Math.PI * 2;
    const reach = random() * 0.48;
    const x = Math.cos(angle) * reach;
    const z = Math.sin(angle) * reach;
    const radius = between(random, 0.02, 0.045);
    kit.ball(x, 0.12, z, radius, between(random, 0.08, 0.3), { sides: 6, steps: 5 });
  }
}
