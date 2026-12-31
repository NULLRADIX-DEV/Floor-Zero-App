import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

export function papers(kit: Kit, random: Random, top: number): void {
  for (let index = 0; index < 4; index += 1) {
    const z = between(random, -0.18, 0);
    const tone = between(random, 0.75, 0.95);
    const yaw = between(random, -0.4, 0.4);
    kit.small(index * 0.19, top + 0.001 * index, z, 0.2, 0.002, 0.28, tone, { turn: [0, yaw, 0] });
  }
}
