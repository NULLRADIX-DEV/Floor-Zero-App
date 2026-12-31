import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

export interface Row {
  width: number; // of the whole shelf
  floor: number;
  height: number; // room for what stands on it
  full: boolean;
}

// books from the left edge on, returns where the next thing may stand
function bookGroup(kit: Kit, random: Random, row: Row, left: number): number {
  const count = Math.floor(3 + random() * 7);
  let x = left;
  for (let index = 0; index < count && x < row.width / 2 - 0.06; index += 1) {
    const thickness = between(random, 0.018, 0.042);
    const height = Math.min(row.height, between(random, 0.17, 0.27));
    const z = between(random, -0.01, 0.03);
    const depth = between(random, 0.15, 0.2);
    const tone = between(random, 0.08, 0.72);
    kit.box(x + thickness / 2, row.floor, z, thickness - 0.002, height, depth, tone, {
      edge: 0.28,
      minor: true,
    });
    if (random() > 0.5) label(kit, random, x + thickness / 2, row.floor, height, thickness);
    x += thickness;
  }
  return x + 0.015;
}

function label(
  kit: Kit,
  random: Random,
  x: number,
  floor: number,
  height: number,
  thickness: number,
): void {
  const tone = between(random, 0.5, 0.95);
  const y = floor + height * 0.68;
  kit.box(x, y, 0.108, thickness * 0.55, height * 0.12, 0.012, tone, { edge: 0 });
}

function folder(kit: Kit, random: Random, row: Row, left: number): number {
  const height = Math.min(row.height, 0.16);
  const style = { edge: 0.45, minor: true };
  kit.box(left + 0.1, row.floor, 0.02, 0.18, height, 0.22, between(random, 0.16, 0.34), style);
  kit.small(left + 0.1, row.floor + 0.09, 0.135, 0.06, 0.03, 0.006, 0.8, { edge: 0 });
  return left + 0.22;
}

export function fillRow(kit: Kit, random: Random, row: Row): void {
  let x = -row.width / 2 + 0.05;
  while (x < row.width / 2 - 0.07) {
    const chance = random();
    if (chance < 0.8 || row.full) x = bookGroup(kit, random, row, x);
    else if (chance < 0.87) x = folder(kit, random, row, x);
    else if (chance < 0.94) {
      const tone = between(random, 0.3, 0.8);
      kit.ball(x + 0.07, row.floor + 0.06, 0.02, 0.06, tone, { finish: 'gloss' });
      x += 0.16;
    } else x += 0.1;
  }
}
