import type { Kit } from '../../kit';

export const worktop = 0.92;

const length = 7.4;

// cupboards and worktop, from the origin along +x
export function counter(kit: Kit): void {
  const middle = length / 2;
  kit.box(middle, 0.08, 0, length, 0.8, 0.6, 0.2, { edge: 0.6 });
  kit.box(middle, 0, -0.03, length, 0.08, 0.52, 0.06, { edge: 0 });
  kit.box(middle, 0.88, 0.01, length + 0.02, 0.04, 0.66, 0.62, { finish: 'gloss', edge: 0.95 });
  for (let index = 0; index < 10; index += 1) {
    const x = 0.37 + index * 0.74;
    kit.small(x, 0.1, 0.306, 0.72, 0.76, 0.015, 0.23, { edge: 0.4, minor: false });
    kit.small(x, 0.79, 0.322, 0.4, 0.014, 0.02, 0.8, { finish: 'metal' });
  }
}
