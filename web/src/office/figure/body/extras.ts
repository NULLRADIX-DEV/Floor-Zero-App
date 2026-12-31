import { CylinderGeometry, SphereGeometry, TorusGeometry } from 'three';
import type { Extra } from '../../state';
import { ease } from '../ease';
import { insideSkull, shapeHead, skull } from './head';
import { cull, tube, type Body, type Tones } from './shape';

const { depth, middle } = skull;

const frame = 0.06;
const phoneTone = 0.1;

function glasses(body: Body): void {
  for (const side of [-1, 1]) {
    const rim = new TorusGeometry(0.0225, 0.0028, 4, 20).scale(1.12, 0.92, 1);
    body.add('head', rim, frame, { at: [side * 0.037, middle + 0.009, depth + 0.002] });
    const arm = tube(
      [
        [side * 0.062, middle + 0.012, depth - 0.002],
        [side * 0.1, middle + 0.012, 0.045],
        [side * 0.101, middle + 0.004, -0.012],
      ],
      0.0025,
      6,
      4,
    );
    body.add('head', arm, frame);
  }
  const bridge = tube(
    [
      [-0.013, middle + 0.013, depth + 0.004],
      [0, middle + 0.017, depth + 0.008],
      [0.013, middle + 0.013, depth + 0.004],
    ],
    0.0025,
    4,
    4,
  );
  body.add('head', bridge, frame);
}

function beard(body: Body, { hair }: Tones): void {
  const chin = new SphereGeometry(1, 28, 20);
  const position = chin.getAttribute('position');
  for (let vertex = 0; vertex < position.count; vertex += 1) {
    const x = position.getX(vertex);
    const y = position.getY(vertex);
    const z = position.getZ(vertex);
    const full = ease(-0.24, -0.4, y + 0.25 * Math.abs(x)) * ease(-0.25, 0.15, z);
    const radius = 0.93 + full * 0.14;
    position.setXYZ(vertex, x * radius, y * radius, z * radius);
  }
  const grown = cull(shapeHead(chin, 0.85), insideSkull);
  body.add('head', grown, hair * 0.9, { at: [0, middle, 0] });
  const moustache = tube(
    [
      [-0.03, middle - 0.046, depth - 0.013],
      [0, middle - 0.04, depth - 0.001],
      [0.03, middle - 0.046, depth - 0.013],
    ],
    0.0065,
    8,
  );
  body.add('head', moustache, hair * 0.9);
}

function phones(body: Body): void {
  const band = new TorusGeometry(0.117, 0.009, 8, 24, Math.PI);
  body.add('head', band, phoneTone, { at: [0, middle + 0.025, 0] });
  for (const side of [-1, 1]) {
    const flat = [0, 0, Math.PI / 2] as const;
    body.add('head', new CylinderGeometry(0.034, 0.034, 0.026, 18), phoneTone, {
      at: [side * 0.114, middle - 0.005, 0],
      turn: flat,
    });
    body.add('head', new CylinderGeometry(0.02, 0.02, 0.004, 14), 0.85, {
      at: [side * 0.129, middle - 0.005, 0],
      turn: flat,
    });
  }
}

const extras: Readonly<Record<Extra, (body: Body, tones: Tones) => void>> = {
  none: () => {},
  glasses,
  beard,
  phones,
};

export const addExtra = (body: Body, extra: Extra, tones: Tones): void =>
  extras[extra](body, tones);
