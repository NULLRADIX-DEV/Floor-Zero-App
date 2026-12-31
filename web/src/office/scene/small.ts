import { PlaneGeometry, TorusGeometry } from 'three';
import { between, type Random } from '../random';
import type { Kit, Style } from './kit';

export function mug(kit: Kit, x: number, y: number, z: number, tone = 0.8): void {
  const body = [
    [0, 0],
    [0.034, 0],
    [0.038, 0.01],
    [0.04, 0.09],
    [0.035, 0.09],
    [0.033, 0.02],
    [0, 0.018],
  ] as const;
  kit.turned(body, x, y, z, tone, { finish: 'gloss', sides: 16 });
  kit.cylinder(x, y + 0.07, z, 0.034, 0.034, 0.002, 0.06, { edge: 0, sides: 14 });
  kit.at({ x: x + 0.042, y: y + 0.047, z, roll: -Math.PI * 0.55 }, () => {
    kit.add(new TorusGeometry(0.024, 0.006, 6, 12, Math.PI * 1.1), tone, { finish: 'gloss' });
  });
}

function book(kit: Kit, width: number, thickness: number, depth: number, cover: number): void {
  kit.box(0, 0, 0, width, thickness, depth, cover, { edge: 0.45, minor: true });
  kit.box(0.004, 0.004, 0.003, width - 0.004, thickness - 0.008, depth - 0.002, 0.82, { edge: 0 });
}

export function books(
  kit: Kit,
  random: Random,
  x: number,
  y: number,
  z: number,
  count: number,
  yaw = 0,
): void {
  kit.at({ x, y, z, yaw }, () => {
    let height = 0;
    for (let index = 0; index < count; index += 1) {
      const thickness = between(random, 0.022, 0.045);
      const width = between(random, 0.17, 0.23);
      const depth = between(random, 0.12, 0.16);
      const place = {
        x: between(random, -0.012, 0.012),
        y: height,
        z: between(random, -0.012, 0.012),
        yaw: between(random, -0.2, 0.2),
      };
      kit.at(place, () => book(kit, width, thickness, depth, between(random, 0.12, 0.8)));
      height += thickness;
    }
  });
}

// pointed at both ends, hollow, bent down to the tip, grows from the origin along +z
function leafShape(width: number, length: number): PlaneGeometry {
  const shape = new PlaneGeometry(width, length, 4, 6);
  const points = shape.getAttribute('position');
  for (let index = 0; index < points.count; index += 1) {
    const along = Math.max(0, points.getY(index) / length + 0.5);
    const across = (points.getX(index) / width) * 2;
    const spread = Math.sin(along ** 0.7 * Math.PI) + 0.02;
    const height = 0.06 * length * (1 - across * across) - along * along * length * 0.25;
    points.setXYZ(index, ((across * width) / 2) * spread, height, along * length);
  }
  shape.computeVertexNormals();
  return shape;
}

export function leaf(
  kit: Kit,
  width: number,
  length: number,
  tone: number,
  style: Style = {},
): void {
  kit.add(leafShape(width, length), tone, { finish: 'leaf', ...style });
}
