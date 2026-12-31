import type { Kit } from '../../kit';
import { mug } from '../../small';

export function fittings(kit: Kit): void {
  // bench
  kit.soft(0, 0.42, -0.36, 1.1, 0.1, 0.36, 0.36, 0.04);
  kit.box(0, 0.06, -0.36, 1.05, 0.36, 0.3, 0.14, { edge: 0.4 });
  // shelf to write on
  kit.box(-0.42, 0.98, 0.1, 0.34, 0.03, 0.5, 0.5, { edge: 0.7 });
  mug(kit, -0.42, 1.01, 0.1);
  // ceiling lamp
  kit.box(0, 2.14, 0, 0.5, 0.012, 0.5, 1.9, { finish: 'glow', edge: 0 });
}
