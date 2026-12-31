import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

// a phone or tablet leaning back, its screen lit
export function device(kit: Kit, random: Random, width: number, height: number): void {
  kit.box(0, 0.02, 0, width, height, 0.012, 0.04, { finish: 'gloss', edge: 0.8 });
  const glow = between(random, 0.7, 1.1);
  kit.box(0, 0.035, 0.008, width - 0.015, height - 0.03, 0.002, glow, { finish: 'glow', edge: 0 });
}
