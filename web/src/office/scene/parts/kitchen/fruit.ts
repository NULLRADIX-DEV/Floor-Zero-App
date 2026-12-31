import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

const bowl = [
  [0, 0],
  [0.07, 0],
  [0.17, 0.08],
  [0.165, 0.085],
  [0.06, 0.012],
  [0, 0.012],
] as const;

// a bowl with six pieces around one on top
export function fruit(kit: Kit, random: Random): void {
  kit.turned(bowl, 0, 0, 0, 0.85, { finish: 'gloss', sides: 28 });
  for (let index = 0; index < 7; index += 1) {
    const angle = (index / 6) * Math.PI * 2;
    const [radius, height] = index === 6 ? [0, 0.13] : [0.08, 0.075];
    const x = Math.cos(angle) * radius;
    const z = Math.sin(angle) * radius;
    kit.ball(x, height, z, 0.04, between(random, 0.25, 0.6), { finish: 'gloss' });
  }
}
