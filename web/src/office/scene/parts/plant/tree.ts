import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';
import { leaf } from '../../small';

const leaves = 95;

// thin trunk with a ball of leaves
export function tree(kit: Kit, random: Random): void {
  kit.tube(
    [
      [0, 0.28, 0],
      [0.02, 0.7, 0.01],
      [-0.02, 1.05, 0],
    ],
    0.018,
    0.25,
    { sides: 7 },
  );
  for (let index = 0; index < leaves; index += 1) {
    const angle = random() * Math.PI * 2;
    const up = between(random, -1, 1);
    const out = Math.sqrt(1 - up * up) * between(random, 0.2, 0.4);
    const place = {
      x: Math.cos(angle) * out,
      y: 1.22 + up * 0.34,
      z: Math.sin(angle) * out,
      yaw: between(random, 0, Math.PI * 2),
      pitch: between(random, -0.8, 0.9),
    };
    kit.at(place, () => leaf(kit, 0.055, 0.12, between(random, 0.24, 0.55)));
  }
}
