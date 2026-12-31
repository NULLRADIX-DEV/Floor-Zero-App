import type { Kit } from '../../kit';

export function toaster(kit: Kit): void {
  kit.soft(0, 0, 0, 0.3, 0.19, 0.17, 0.7, 0.035, { finish: 'metal', edge: 0.5, crease: 30 });
  for (const side of [-1, 1])
    kit.box(0, 0.186, side * 0.035, 0.22, 0.008, 0.025, 0.02, { edge: 0 });
}
