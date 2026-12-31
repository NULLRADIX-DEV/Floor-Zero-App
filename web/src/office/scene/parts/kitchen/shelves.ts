import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';
import { mug } from '../../small';

const bottle = [
  [0, 0],
  [0.035, 0],
  [0.037, 0.13],
  [0.014, 0.19],
  [0.014, 0.24],
  [0, 0.24],
] as const;

const depth = -0.2;

function jar(kit: Kit, x: number, y: number): void {
  kit.cylinder(x, y, depth, 0.05, 0.05, 0.13, 0.35);
  kit.cylinder(x, y + 0.13, depth, 0.052, 0.052, 0.015, 0.8, { finish: 'metal' });
}

// a mug, a bottle, a jar or a gap
function thing(kit: Kit, random: Random, x: number, y: number): void {
  const pick = random();
  if (pick < 0.5) mug(kit, x, y, depth, between(random, 0.3, 0.95));
  else if (pick < 0.75)
    kit.turned(bottle, x, y, depth, between(random, 0.1, 0.6), { finish: 'gloss' });
  else if (pick < 0.9) jar(kit, x, y);
}

export function shelves(kit: Kit, random: Random): void {
  for (const y of [1.53, 1.93]) {
    kit.box(3.3, y - 0.03, depth, 5.4, 0.03, 0.24, 0.5, { edge: 0.85 });
    for (let index = 0; index < 26; index += 1) thing(kit, random, 0.75 + index * 0.2, y);
  }
}
