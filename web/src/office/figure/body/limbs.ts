import { BoxGeometry, CylinderGeometry, TorusGeometry } from 'three';
import { loft, lying, tip, tube, type Body, type Tones } from './shape';

export interface Wear {
  shortSleeves: boolean;
  watch: boolean;
  shoes: number; // tone
  laces: number;
}

const arms = [
  ['armLeft', 'foreLeft', 1],
  ['armRight', 'foreRight', -1],
] as const;

const legs = [
  ['thighLeft', 'shinLeft', 'footLeft'],
  ['thighRight', 'shinRight', 'footRight'],
] as const;

function addHand(body: Body, bone: string, side: number, skin: number): void {
  const palm = loft(
    [
      [-0.2, 0.021, 0.024],
      [-0.225, 0.024, 0.03],
      [-0.262, 0.021, 0.038],
      [-0.285, 0.016, 0.036],
    ],
    12,
    'first',
  );
  body.add(bone, palm, skin);
  for (let finger = 0; finger < 4; finger += 1) {
    const shape = tube(
      [
        [-side * 0.001, -0.275, -0.026 + finger * 0.0175],
        [-side * 0.006, -0.305, -0.027 + finger * 0.018],
        [-side * 0.017, -0.328 + Math.abs(finger - 1.6) * 0.006, -0.025 + finger * 0.0172],
      ],
      0.0086,
      4,
    );
    body.add(bone, tip(shape), skin);
    body.add(bone, shape, skin);
  }
  const thumb = tube(
    [
      [0, -0.232, 0.028],
      [-side * 0.006, -0.255, 0.046],
      [-side * 0.012, -0.278, 0.05],
    ],
    0.0095,
    4,
  );
  body.add(bone, tip(thumb), skin);
  body.add(bone, thumb, skin);
}

export function addArms(body: Body, { skin, cloth, trim }: Tones, wear: Wear): void {
  const sleeve = wear.shortSleeves ? skin * 0.96 : cloth;
  for (const [upper, fore, side] of arms) {
    const upperArm = loft(
      [
        [0.063, 0.008, 0.01, -side * 0.016],
        [0.057, 0.028, 0.032, -side * 0.013],
        [0.036, 0.047, 0.052, -side * 0.006],
        [0, 0.052, 0.057],
        [-0.04, 0.054, 0.057],
        [-0.12, 0.051, 0.053],
        [-0.27, 0.043, 0.045],
        [-0.3, 0.034, 0.036],
        [-0.312, 0.012, 0.012],
      ],
      14,
    );
    body.add(upper, upperArm, sleeve);
    if (wear.shortSleeves) {
      const shortSleeve = loft(
        [
          [0.069, 0.008, 0.01, -side * 0.016],
          [0.062, 0.032, 0.036, -side * 0.013],
          [0.04, 0.052, 0.057, -side * 0.006],
          [0, 0.061, 0.065],
          [-0.04, 0.064, 0.066],
          [-0.15, 0.064, 0.064],
          [-0.152, 0.054, 0.054],
        ],
        14,
      );
      body.add(upper, shortSleeve, cloth);
    }
    const foreArm = loft(
      [
        [0.028, 0.034, 0.036],
        [0, 0.043, 0.045],
        [-0.1, 0.041, 0.042],
        [-0.2, 0.033, 0.035],
        [-0.215, 0.024, 0.026],
      ],
      14,
      'both',
    );
    body.add(fore, foreArm, sleeve);
    if (!wear.shortSleeves)
      body.add(fore, new TorusGeometry(0.032, 0.0085, 6, 16), trim, {
        at: [0, -0.205, 0],
        turn: lying,
      });
    addHand(body, fore, side, skin);
  }
  if (wear.watch) {
    body.add('foreLeft', new TorusGeometry(0.031, 0.006, 6, 18), 0.08, {
      at: [0, -0.193, 0],
      turn: lying,
    });
    body.add('foreLeft', new CylinderGeometry(0.017, 0.017, 0.008, 14), 0.9, {
      at: [0.034, -0.193, 0],
      turn: [0, 0, Math.PI / 2],
    });
  }
}

function addHips(body: Body, pants: number, width: number): void {
  const hips = loft(
    [
      [-0.1, 0.13 * width, 0.098],
      [-0.05, 0.152 * width, 0.108],
      [0.02, 0.153 * width, 0.104],
      [0.06, 0.148 * width, 0.098],
    ],
    24,
  );
  body.add('pelvis', hips, pants);
  const belt = loft(
    [
      [0.028, 0.154 * width, 0.104],
      [0.056, 0.152 * width, 0.102],
    ],
    24,
  );
  body.add('pelvis', belt, 0.07);
  body.add('pelvis', new BoxGeometry(0.034, 0.026, 0.006), 0.8, {
    at: [0, 0.042, 0.104],
  });
}

function addShoe(body: Body, foot: string, wear: Wear): void {
  const upper = loft(
    [
      [-0.055, 0.043, 0.108, 0, 0.04, 0.75],
      [-0.025, 0.046, 0.108, 0, 0.04, 0.8],
      [0, 0.042, 0.078, 0, 0.018, 0.9],
      [0.03, 0.034, 0.046, 0, 0],
    ],
    18,
    'first',
  );
  body.add(foot, upper, wear.shoes);
  const sole = loft(
    [
      [-0.082, 0.046, 0.116, 0, 0.042, 0.72],
      [-0.05, 0.047, 0.117, 0, 0.042, 0.72],
    ],
    20,
  );
  body.add(foot, sole, 0.93);
  for (let row = 0; row < 3; row += 1) {
    const y = -0.008 + row * 0.012;
    const z = 0.1 - row * 0.02;
    const lace = tube(
      [
        [-0.024, y, z],
        [0, y + 0.008, z],
        [0.024, y, z],
      ],
      0.0032,
      3,
      4,
    );
    body.add(foot, lace, wear.laces);
  }
}

export function addLegs(body: Body, { pants }: Tones, width: number, wear: Wear): void {
  addHips(body, pants, width);
  for (const [thigh, shin, foot] of legs) {
    const upperLeg = loft(
      [
        [0.05, 0.06, 0.075],
        [0, 0.08, 0.09],
        [-0.12, 0.078, 0.084],
        [-0.3, 0.06, 0.066],
        [-0.425, 0.053, 0.058],
        [-0.462, 0.04, 0.046],
        [-0.475, 0.015, 0.02],
      ],
      16,
      'first',
    );
    body.add(thigh, upperLeg, pants);
    const lowerLeg = loft(
      [
        [0.035, 0.042, 0.046],
        [0, 0.053, 0.058],
        [-0.1, 0.056, 0.062, 0, -0.008],
        [-0.24, 0.047, 0.05, 0, -0.004],
        [-0.375, 0.05, 0.054],
        [-0.385, 0.045, 0.049],
      ],
      16,
    );
    body.add(shin, lowerLeg, pants);
    body.add(shin, new TorusGeometry(0.05, 0.006, 5, 18), pants * 1.35, {
      at: [0, -0.372, 0],
      turn: lying,
    });
    addShoe(body, foot, wear);
  }
}
