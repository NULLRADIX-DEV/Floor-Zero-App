import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';
import { leaf } from '../../small';

const count = 13;

// big leaves on bent stems
export function split(kit: Kit, random: Random): void {
  for (let index = 0; index < count; index += 1) {
    const angle = (index / count) * Math.PI * 2 + between(random, -0.3, 0.3);
    const height = between(random, 0.4, 1.05);
    const reach = between(random, 0.18, 0.5);
    const [x, z] = [Math.cos(angle) * reach, Math.sin(angle) * reach];
    kit.tube(
      [
        [0, 0.29, 0],
        [x * 0.35, 0.29 + height * 0.6, z * 0.35],
        [x, 0.29 + height, z],
      ],
      0.007,
      0.3,
      { finish: 'leaf', sides: 5 },
    );
    const place = {
      x,
      y: 0.29 + height,
      z,
      yaw: Math.PI / 2 - angle,
      pitch: between(random, 0.3, 0.8),
    };
    kit.at(place, () => {
      leaf(kit, 0.17, 0.3, between(random, 0.26, 0.5), { edge: 0.2, minor: true, crease: 60 });
    });
  }
}
