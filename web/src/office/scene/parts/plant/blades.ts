import { PlaneGeometry } from 'three';
import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

const count = 17;

// long narrow leaf that rises from the soil and bends outwards
function blade(reach: number, height: number, width: number): PlaneGeometry {
  const shape = new PlaneGeometry(1, 1, 2, 9);
  const points = shape.getAttribute('position');
  for (let index = 0; index < points.count; index += 1) {
    const along = Math.max(0, points.getY(index) + 0.5);
    const across = points.getX(index) * 2;
    const spread = Math.sin(along ** 0.55 * Math.PI) * width + 0.003;
    const out = reach * along * along * 0.75;
    const up = height * (along - 0.28 * along ** 2 * reach);
    points.setXYZ(index, across * spread, 0.29 + up + Math.abs(across) * 0.012, out + 0.02);
  }
  shape.computeVertexNormals();
  return shape;
}

export function blades(kit: Kit, random: Random): void {
  for (let index = 0; index < count; index += 1) {
    const yaw = (index / count) * Math.PI * 2 + between(random, -0.2, 0.2);
    const reach = between(random, 0.25, 0.85);
    const height = between(random, 0.55, 1.05);
    const shape = blade(reach, height, between(random, 0.035, 0.055));
    kit.at({ yaw }, () => {
      const style = { finish: 'leaf', edge: 0.22, minor: true, crease: 60 } as const;
      kit.add(shape, between(random, 0.24, 0.52), style);
    });
  }
}
