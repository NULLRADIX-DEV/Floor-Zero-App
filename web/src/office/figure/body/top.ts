import { BoxGeometry, TorusGeometry } from 'three';
import type { Top } from '../../state';
import { ball, cull, loft, lying, tube, type Body, type Ring, type Tones } from './shape';

type Garment = (body: Body, tones: Tones, width: number) => void;

// y, half width, half depth, x, z of chest and belly
const torsoRings = (width: number): Ring[] => [
  // round inside the hips, so that no edge stands out of a bent back
  [-0.13, 0.1 * width, 0.05],
  [-0.112, 0.14 * width, 0.088],
  [-0.095, 0.15 * width, 0.0985],
  [-0.05, 0.15 * width, 0.102, 0, 0.002],
  [0.06, 0.158 * width, 0.108, 0, 0.004],
  [0.18, 0.18 * width, 0.114, 0, 0.005],
  [0.265, 0.199 * width, 0.106, 0, 0],
  [0.312, 0.203 * width, 0.092, 0, -0.004],
  [0.347, 0.184 * width, 0.08, 0, -0.006],
  [0.378, 0.132 * width, 0.07, 0, -0.006],
  [0.405, 0.08, 0.062, 0, -0.006],
  [0.425, 0.058, 0.056, 0, -0.004],
];

// chest and belly, under every kind of top
function addTorso(body: Body, cloth: number, width: number): void {
  body.add('chest', loft(torsoRings(width), 26), cloth);
}

const insideTorso = (width: number) => {
  const rings = torsoRings(width);
  return (x: number, y: number, z: number): boolean => {
    const above = rings.findIndex((ring) => ring[0] >= y);
    if (above < 1) return false;
    const [from, to] = [rings[above - 1]!, rings[above]!];
    const part = (y - from[0]) / (to[0] - from[0]);
    const at = (field: 1 | 2 | 4) => {
      const start = from[field] ?? 0;
      return start + ((to[field] ?? 0) - start) * part;
    };
    return (x / at(1)) ** 2 + ((z - at(4)) / at(2)) ** 2 < 0.95;
  };
};

const hoodie: Garment = (body, { cloth, trim }, width) => {
  const buried = insideTorso(width);
  const collar = new TorusGeometry(0.085, 0.034, 9, 22).scale(1.05, 0.95, 1);
  const ring = body.add('chest', collar, cloth * 0.92, {
    at: [0, 0.395, -0.03],
    turn: [Math.PI / 2 + 0.45, 0, 0],
  });
  cull(ring, buried);
  const hood = ball(0.085, { stretch: [1.15, 1, 0.6], around: 16, down: 12 });
  cull(body.add('chest', hood, cloth * 0.9, { at: [0, 0.35, -0.095] }), buried);
  for (const side of [-1, 1]) {
    const string = tube(
      [
        [side * 0.035, 0.37, 0.075],
        [side * 0.04, 0.3, 0.116],
        [side * 0.038, 0.22, 0.125],
      ],
      0.0042,
      6,
    );
    body.add('chest', string, trim);
    body.add('chest', ball(0.006), trim, { at: [side * 0.038, 0.215, 0.126] });
  }
  const pocket = loft(
    [
      [-0.075, 0.1, 0.012, 0, 0.1, 0.6],
      [0, 0.095, 0.014, 0, 0.104, 0.6],
      [0.045, 0.062, 0.01, 0, 0.108, 0.6],
    ],
    16,
  );
  body.add('chest', pocket, cloth * 0.86);
};

const shirt: Garment = (body, { trim }) => {
  for (const side of [-1, 1])
    body.add('chest', new BoxGeometry(0.058, 0.012, 0.05), trim, {
      at: [side * 0.04, 0.405, 0.058],
      turn: [0.7, side * 0.5, side * -0.35],
    });
  body.add('chest', new BoxGeometry(0.013, 0.4, 0.004), trim, {
    at: [0, 0.15, 0.117],
    turn: [-0.02, 0, 0],
  });
  for (let button = 0; button < 5; button += 1)
    body.add('chest', ball(0.0055, { stretch: [1, 1, 0.5], around: 7, down: 5 }), 0.92, {
      at: [0, 0.31 - button * 0.075, 0.121 - (button > 3 ? 0.006 : 0)],
    });
  body.add('chest', new BoxGeometry(0.055, 0.06, 0.004), trim, {
    at: [0.075, 0.2, 0.115],
    turn: [0, 0.25, 0],
  });
};

const blazer: Garment = (body, { trim }) => {
  const opening = loft(
    [
      [0.1, 0.004, 0.01, 0, 0.108],
      [0.25, 0.036, 0.012, 0, 0.108],
      [0.36, 0.056, 0.012, 0, 0.085],
      [0.4, 0.05, 0.012, 0, 0.062],
    ],
    10,
  );
  body.add('chest', opening, 0.9);
  for (const side of [-1, 1]) {
    const lapel = loft(
      [
        [0.08, 0.006, 0.006, side * 0.008, 0.119],
        [0.24, 0.03, 0.008, side * 0.054, 0.117],
        [0.3, 0.034, 0.008, side * 0.066, 0.108],
        [0.4, 0.014, 0.01, side * 0.06, 0.055],
      ],
      10,
    );
    body.add('chest', lapel, trim);
    body.add('chest', ball(0.007, { stretch: [1, 1, 0.5], around: 8, down: 6 }), 0.75, {
      at: [0.012, 0.03 - (side > 0 ? 0.06 : 0), 0.115],
    });
    body.add('chest', new BoxGeometry(0.075, 0.014, 0.008), trim, {
      at: [side * 0.088, -0.03, 0.1],
      turn: [0, side * 0.35, 0],
    });
  }
};

const sweater: Garment = (body, { trim }, width) => {
  const buried = insideTorso(width);
  body.add('chest', new TorusGeometry(0.06, 0.015, 8, 24), trim, {
    at: [0, 0.415, -0.004],
    turn: lying,
  });
  for (let stripe = 0; stripe < 3; stripe += 1) {
    const band = new TorusGeometry(0.17 * width, 0.003, 5, 32).scale(1, 0.65, 1);
    const at = [0, 0.12 + stripe * 0.035, 0.005] as const;
    cull(body.add('chest', band, trim, { at, turn: lying }), buried);
  }
};

const tee: Garment = (body, { trim }) => {
  body.add('chest', new TorusGeometry(0.061, 0.007, 6, 22), trim, {
    at: [0, 0.415, -0.004],
    turn: lying,
  });
  body.add('chest', new BoxGeometry(0.07, 0.07, 0.003), trim, {
    at: [0, 0.21, 0.121],
    turn: [0, 0, Math.PI / 4],
  });
};

const garments: Readonly<Record<Top, Garment>> = { shirt, tee, hoodie, sweater, blazer };

export function addTop(body: Body, top: Top, tones: Tones, width: number): void {
  addTorso(body, tones.cloth, width);
  garments[top](body, tones, width);
}
