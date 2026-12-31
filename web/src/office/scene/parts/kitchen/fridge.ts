import { PlaneGeometry } from 'three';
import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

function doors(kit: Kit): void {
  kit.box(0, 0.04, 0, 0.8, 1.95, 0.66, 0.38, { finish: 'metal', edge: 0.95 });
  kit.line([-0.4, 0.72, 0.332], [0.4, 0.72, 0.332], 0.8);
  kit.line([0, 0.72, 0.332], [0, 1.99, 0.332], 0.8);
  for (const side of [-1, 1])
    kit.small(side * 0.05, 1, 0.35, 0.02, 0.62, 0.035, 0.85, { finish: 'metal' });
  kit.small(0, 0.6, 0.35, 0.5, 0.02, 0.035, 0.85, { finish: 'metal' });
  kit.box(-0.2, 1.3, 0.333, 0.16, 0.24, 0.012, 0.05, { finish: 'gloss', edge: 0.5 });
}

// slips of paper on the right door
function notes(kit: Kit, random: Random): void {
  for (let index = 0; index < 5; index += 1) {
    const x = 0.12 + (index % 3) * 0.1;
    const y = 1.55 - Math.floor(index / 3) * 0.16;
    const tone = between(random, 0.6, 0.95);
    const roll = between(random, -0.15, 0.15);
    kit.at({ x, y, z: 0.336 }, () => {
      kit.add(new PlaneGeometry(0.08, 0.1), tone, { turn: [0, 0, roll] });
    });
  }
}

export function fridge(kit: Kit, random: Random): void {
  doors(kit);
  notes(kit, random);
}
