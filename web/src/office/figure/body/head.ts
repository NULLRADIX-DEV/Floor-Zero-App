import { BufferGeometry, SphereGeometry } from 'three';
import { ball, cull, frontHalf, loft, tube, type Body } from './shape';

// half sizes of the skull and its middle above the head bone
export const skull = Object.freeze({ width: 0.097, height: 0.132, depth: 0.115, middle: 0.174 });

// turns a unit ball into a head, the chin gets narrow
export function shapeHead<G extends BufferGeometry>(geometry: G, narrowing = 1): G {
  const position = geometry.getAttribute('position');
  for (let vertex = 0; vertex < position.count; vertex += 1) {
    let x = position.getX(vertex);
    let y = position.getY(vertex);
    let z = position.getZ(vertex);
    const low = Math.max(0, -y);
    x *= 1 - 0.34 * low * low * narrowing;
    z *= z > 0 ? 1 - 0.1 * low : 1 - 0.3 * low;
    if (y < 0 && z < 0) y *= 0.86;
    position.setXYZ(vertex, x * skull.width, y * skull.height, z * skull.depth);
  }
  geometry.computeVertexNormals();
  return geometry;
}

// x, y, z from the middle of the skull
export function insideSkull(x: number, y: number, z: number): boolean {
  let up = y / skull.height;
  if (up < 0 && z < 0) up /= 0.86;
  const low = Math.max(0, -up);
  const side = x / skull.width / (1 - 0.34 * low * low);
  const front = z / skull.depth / (z > 0 ? 1 - 0.1 * low : 1 - 0.3 * low);
  return side * side + up * up + front * front < 0.96;
}

// covered takes places on the unit ball the skull is made from
export function addHead(
  body: Body,
  skin: number,
  brow: number,
  covered: (x: number, y: number, z: number) => boolean,
): void {
  const { width, depth, middle } = skull;
  const neck = loft(
    [
      [-0.04, 0.054, 0.054],
      [0.02, 0.047, 0.05],
      [0.085, 0.046, 0.05],
    ],
    14,
    'both',
  );
  body.add('head', neck, skin * 0.93);
  const face = shapeHead(cull(new SphereGeometry(1, 28, 20), covered));
  body.add('head', face, skin, { at: [0, middle, 0] });
  body.add('head', ball(0.0135, { stretch: [0.8, 1.25, 1] }), skin * 0.97, {
    at: [0, middle - 0.017, depth + 0.004],
  });
  body.add('head', ball(0.01, { stretch: [1.3, 0.8, 0.9] }), skin * 0.95, {
    at: [0, middle - 0.03, depth + 0.007],
  });
  for (const side of [-1, 1]) {
    const outer = { from: side > 0 ? Math.PI / 2 : -Math.PI / 2, sweep: Math.PI };
    body.add('head', ball(0.02, { stretch: [0.45, 1.15, 0.8], ...outer }), skin * 0.94, {
      at: [side * (width + 0.001), middle - 0.008, -0.004],
    });
    body.add('head', ball(0.0145, { stretch: [1.15, 0.8, 0.75], ...frontHalf }), 0.82, {
      at: [side * 0.036, middle + 0.012, depth - 0.019],
    });
    const iris = { stretch: [1, 1.05, 0.6], around: 10, down: 8, ...frontHalf } as const;
    body.add('head', ball(0.0085, iris), 0.04, {
      at: [side * 0.0355, middle + 0.012, depth - 0.0095],
    });
    body.add('head', ball(0.0026, { around: 5, down: 4 }), 1, {
      at: [side * 0.0355 + 0.003, middle + 0.0155, depth - 0.0045],
    });
    const eyebrow = tube(
      [
        [side * 0.02, middle + 0.034, depth - 0.006],
        [side * 0.038, middle + 0.04, depth - 0.012],
        [side * 0.056, middle + 0.033, depth - 0.027],
      ],
      0.0036,
      6,
    );
    body.add('head', eyebrow, brow);
  }
  const mouth = tube(
    [
      [-0.019, middle - 0.0565, depth - 0.0165],
      [0, middle - 0.0575, depth - 0.0095],
      [0.019, middle - 0.0565, depth - 0.0165],
    ],
    0.0032,
    8,
  );
  body.add('head', mouth, skin * 0.5);
}
