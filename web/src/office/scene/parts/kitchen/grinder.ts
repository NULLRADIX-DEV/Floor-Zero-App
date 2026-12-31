import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

export function grinder(kit: Kit, random: Random): void {
  kit.cylinder(0, 0, 0, 0.06, 0.05, 0.2, 0.12, { finish: 'gloss' });
  kit.cylinder(0, 0.2, 0, 0.05, 0.08, 0.14, 0.5, { finish: 'glass' });
  for (let index = 0; index < 30; index += 1) {
    const x = between(random, -0.045, 0.045);
    const y = 0.22 + random() * 0.07;
    const z = between(random, -0.045, 0.045);
    kit.ball(x, y, z, 0.011, 0.14, { sides: 5, steps: 4 });
  }
}
