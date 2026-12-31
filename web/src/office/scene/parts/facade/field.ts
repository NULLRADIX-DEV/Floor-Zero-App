import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

export const facadeHeight = 2.9;
export const sillTop = 0.66;
export const paneHeight = facadeHeight - 0.94;

const slatGap = 0.055;

function blind(kit: Kit, random: Random, middle: number, width: number): void {
  const slats = Math.floor(between(random, 5, 14));
  const top = facadeHeight - 0.33;
  for (let index = 0; index < slats; index += 1)
    kit.small(middle, top - index * slatGap, 0, width - 0.14, 0.006, 0.05, 0.5, { edge: 0.22 });
  kit.small(middle, top - 0.02 - slats * slatGap, 0, width - 0.14, 0.02, 0.05, 0.6, { edge: 0.4 });
}

// what sits between two posts
export function field(kit: Kit, random: Random, from: number, width: number): void {
  const middle = from + width / 2;
  kit.box(middle, 1.95, -0.1, width, 0.045, 0.08, 0.3, { finish: 'metal', edge: 0.4 });
  kit.plane(middle, sillTop + paneHeight / 2, -0.1, width, paneHeight, 1, { finish: 'glass' });
  if (random() > 0.55) blind(kit, random, middle, width);
}
