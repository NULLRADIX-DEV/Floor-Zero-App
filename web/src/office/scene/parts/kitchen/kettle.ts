import type { Kit } from '../../kit';

const jug = [
  [0, 0],
  [0.09, 0],
  [0.095, 0.02],
  [0.075, 0.19],
  [0.05, 0.21],
  [0, 0.215],
] as const;

const handle = [
  [-0.07, 0.18, 0],
  [-0.15, 0.17, 0],
  [-0.14, 0.05, 0],
  [-0.09, 0.04, 0],
] as const;

export function kettle(kit: Kit): void {
  kit.turned(jug, 0, 0, 0, 0.75, { finish: 'metal' });
  kit.tube(handle, 0.01, 0.1);
}
