import type { Kit } from '../../kit';

const columnWidth = 0.465;

export function stand(kit: Kit): void {
  for (const side of [-1, 1]) {
    kit.box(side * 0.95, 0.08, 0, 0.04, 1.85, 0.04, 0.6, { finish: 'metal', edge: 0.5 });
    kit.box(side * 0.95, 0.04, 0, 0.05, 0.04, 0.5, 0.6, { finish: 'metal', edge: 0.4 });
  }
  kit.box(0, 0.75, 0, 1.86, 1.1, 0.03, 0.82, { edge: 1 });
  for (let divider = 1; divider <= 3; divider += 1)
    kit.box(-0.92 + divider * columnWidth, 0.78, 0.016, 0.008, 1.02, 0.003, 0.2, { edge: 0 });
}
