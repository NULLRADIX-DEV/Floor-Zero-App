import { Quaternion, SphereGeometry, TorusGeometry, Vector3 } from 'three';
import { between, type Random } from '../../random';
import type { Hair } from '../../state';
import { ease } from '../ease';
import { insideSkull, shapeHead, skull } from './head';
import { ball, cull, loft, strands, tube, type Body, type Tones } from './shape';

const { width, height, depth, middle } = skull;

type Hairdo = (body: Body, tones: Tones, random: Random) => void;

// height of the hair line over the unit ball
function hairLine(kind: Hair, x: number, z: number): number {
  const front = ease(0.1, 0.75, z);
  if (kind === 'scarf') return 0.42 * front - 1.4 * (1 - front);
  const back = z < -0.25 ? -0.62 : 0.02 - 0.22 * ease(0.2, -0.2, z);
  return front * (0.5 - 0.08 * Math.cos(x * 5)) + (1 - front) * back;
}

// where the skin of the skull can never show, on the unit ball
export const coveredBy =
  (kind: Hair) =>
  (x: number, y: number, z: number): boolean =>
    kind !== 'bald' && kind !== 'cap' && y > hairLine(kind, x, z) + 0.1;

// a full ball that dives below the skin outside the hair line
function shell(kind: Hair): SphereGeometry {
  const geometry = new SphereGeometry(1, 34, 24);
  const position = geometry.getAttribute('position');
  for (let vertex = 0; vertex < position.count; vertex += 1) {
    const x = position.getX(vertex);
    const y = position.getY(vertex);
    const z = position.getZ(vertex);
    const sides = Math.abs(x);
    const line = hairLine(kind, x, z);
    const covered = ease(line - 0.07, line + 0.1, y);
    const angle = Math.atan2(z, x);
    const strand =
      kind === 'scarf'
        ? 0.012 * Math.sin(y * 9 + z * 5)
        : 0.022 * Math.sin(angle * 17 + y * 4) + 0.014 * Math.sin(angle * 31 - y * 7);
    const volume =
      kind === 'curly'
        ? 0.13
        : kind === 'short'
          ? 0.085 + 0.07 * ease(0.2, 0.9, y) * ease(-0.3, 0.8, z)
          : 0.07;
    const radius = 0.9 + covered * (0.1 + volume + strand + (sides > 0.8 ? -0.02 : 0));
    position.setXYZ(vertex, x * radius * width, y * radius * height, z * radius * depth);
  }
  geometry.computeVertexNormals();
  return geometry;
}

const hiddenShell = (rise: number) => (x: number, y: number, z: number) =>
  insideSkull(x, y + rise, z);

const addMane = (body: Body, kind: Hair, tone: number) => {
  const mane = cull(shell(kind), hiddenShell(0.002));
  strands(body.add('head', mane, tone, { at: [0, middle + 0.002, 0] }));
};

const short: Hairdo = (body, { hair }) => addMane(body, 'short', hair);

const long: Hairdo = (body, { hair }) => {
  addMane(body, 'long', hair);
  const back = loft(
    [
      [middle + 0.06, 0.092, 0.05, 0, -0.055],
      [middle - 0.06, 0.108, 0.05, 0, -0.062],
      [middle - 0.17, 0.112, 0.042, 0, -0.068],
      [middle - 0.26, 0.092, 0.026, 0, -0.072],
      [middle - 0.29, 0.06, 0.01, 0, -0.074],
    ],
    18,
  );
  body.add('head', back, hair);
  for (const side of [-1, 1]) {
    const lock = loft(
      [
        [middle + 0.05, 0.02, 0.03, side * 0.092, 0.01],
        [middle - 0.07, 0.023, 0.032, side * 0.102, 0.02],
        [middle - 0.19, 0.017, 0.024, side * 0.1, 0.032],
        [middle - 0.24, 0.005, 0.009, side * 0.094, 0.036],
      ],
      10,
    );
    body.add('head', lock, hair * 0.96);
  }
};

const upright = new Vector3(0, 1, 0);
// rarely reached, keeps every body below its triangles
const mostCurls = 117;

const curly: Hairdo = (body, { hair }, random) => {
  addMane(body, 'curly', hair);
  let grown = 0;
  for (let tried = 0; tried < 150 && grown < mostCurls; tried += 1) {
    const angle = random() * Math.PI * 2;
    const up = between(random, -0.1, 1);
    const across = Math.sqrt(1 - up * up);
    const front = Math.sin(angle) * across;
    // none over the face
    if (front > 0.45 && up < 0.55) continue;
    grown += 1;
    const radius = between(random, 0.012, 0.019);
    const tone = hair * between(random, 0.82, 1.12);
    const outward = new Vector3(Math.cos(angle) * across, up, front);
    const dome = new SphereGeometry(radius, 7, 2, 0, Math.PI * 2, 0, Math.PI * 0.6);
    dome.applyQuaternion(new Quaternion().setFromUnitVectors(upright, outward.normalize()));
    body.add('head', dome, tone, {
      at: [
        Math.cos(angle) * across * width * 1.13,
        middle + up * height * 1.13 + 0.006,
        front * depth * 1.13,
      ],
    });
  }
};

const bun: Hairdo = (body, { hair }) => {
  addMane(body, 'bun', hair);
  body.add('head', ball(0.05, { stretch: [1, 0.92, 1], around: 16, down: 12 }), hair, {
    at: [0, middle + 0.135, -0.062],
  });
  body.add('head', new TorusGeometry(0.028, 0.008, 6, 16), hair * 0.6, {
    at: [0, middle + 0.1, -0.05],
    turn: [Math.PI / 2 - 0.5, 0, 0],
  });
};

const pony: Hairdo = (body, { hair }) => {
  addMane(body, 'pony', hair);
  body.add('head', ball(0.024), hair * 0.5, { at: [0, middle + 0.07, -0.125] });
  const tail = loft(
    [
      [middle + 0.085, 0.02, 0.02, 0, -0.125],
      [middle + 0.04, 0.04, 0.036, 0, -0.165],
      [middle - 0.07, 0.038, 0.032, 0, -0.17],
      [middle - 0.18, 0.02, 0.018, 0, -0.145],
      [middle - 0.22, 0.004, 0.004, 0, -0.135],
    ],
    12,
  );
  body.add('head', tail, hair);
};

const cap: Hairdo = (body, { hair }) => {
  const stubble = cull(shell('short'), hiddenShell(-0.012));
  body.add('head', stubble, 0.3, { at: [0, middle - 0.012, 0] });
  const crown = new SphereGeometry(1, 28, 12, 0, Math.PI * 2, 0, Math.PI * 0.47);
  crown.scale(width * 1.17, height * 1.02, depth * 1.17);
  body.add('head', crown, hair, { at: [0, middle + 0.042, -0.004] });
  const peak = loft(
    [
      [-0.006, 0.086, 0.07, 0, 0, 0.8],
      [0.004, 0.086, 0.07, 0, 0, 0.8],
    ],
    20,
  );
  body.add('head', peak, hair * 0.85, {
    at: [0, middle + 0.052, depth + 0.038],
    turn: [0.16, 0, 0],
  });
  body.add('head', ball(0.01), hair, { at: [0, middle + 0.178, -0.004] });
  const rim = new TorusGeometry(width * 1.17, 0.004, 5, 30).scale(1, depth / width, 1);
  body.add('head', rim, hair * 0.7, {
    at: [0, middle + 0.046, -0.004],
    turn: [Math.PI / 2, 0, 0],
  });
};

const scarf: Hairdo = (body, { hair }) => {
  addMane(body, 'scarf', hair);
  const wrap = loft(
    [
      [middle - 0.07, 0.088, 0.1, 0, -0.004],
      [middle - 0.13, 0.1, 0.108, 0, 0.002],
      [middle - 0.19, 0.125, 0.11, 0, 0.004],
      [middle - 0.23, 0.13, 0.105, 0, 0.004],
    ],
    20,
  );
  body.add('head', wrap, hair * 0.95);
  const fold = tube(
    [
      [0.07, middle - 0.15, 0.1],
      [0.02, middle - 0.18, 0.12],
      [-0.06, middle - 0.2, 0.1],
    ],
    0.017,
  );
  body.add('head', fold, hair * 0.88);
};

const bald: Hairdo = (body, { skin }) => {
  const dome = new SphereGeometry(1, 24, 10, 0, Math.PI * 2, 0, Math.PI * 0.5);
  body.add('head', shapeHead(dome).scale(1.004, 1.004, 1.004), skin * 1.03, {
    at: [0, middle, 0],
  });
};

const hairdos: Readonly<Record<Hair, Hairdo>> = {
  short,
  long,
  curly,
  bun,
  pony,
  cap,
  scarf,
  bald,
};

export const addHair = (body: Body, hair: Hair, tones: Tones, random: Random): void =>
  hairdos[hair](body, tones, random);
