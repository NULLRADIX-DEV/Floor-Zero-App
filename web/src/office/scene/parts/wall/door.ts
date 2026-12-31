import type { Kit } from '../../kit';
import { glassTop } from './heights';

const openAngle = -1.25;

// the leaf stands open, hinged at the start of the gap
function leaf(kit: Kit): void {
  kit.small(0.48, 0.02, 0, 0.92, glassTop - 0.06, 0.03, 0.2, { edge: 0.6, minor: false });
  kit.small(0.84, 1, 0.04, 0.1, 0.02, 0.03, 0.9, { finish: 'metal' });
  kit.box(0.48, 0.95, 0, 0.5, 1.05, 0.034, 0.07, { finish: 'gloss', edge: 0.4 });
}

export function door(kit: Kit, from: number, to: number): void {
  for (const x of [from + 0.025, to - 0.025])
    kit.box(x, 0, 0, 0.05, glassTop, 0.12, 0.4, { edge: 0.75 });
  kit.box((from + to) / 2, glassTop, 0, to - from, 0.05, 0.12, 0.4, { edge: 0.8 });
  kit.at({ x: from + 0.05, z: 0.04, yaw: openAngle }, () => leaf(kit));
}
