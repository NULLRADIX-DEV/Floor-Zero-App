import type { Kit } from '../../kit';

export function glazing(kit: Kit): void {
  for (const side of [-1, 1]) {
    kit.box(side * 0.62, 0.06, 0.57, 0.06, 2.1, 0.06, 0.35, { finish: 'metal', edge: 0.7 });
    kit.plane(side * 0.63, 1.1, 0, 1.1, 2.1, 1, { finish: 'glass', turn: [0, Math.PI / 2, 0] });
  }
  // the look has this pane in the middle, not at the front
  kit.plane(0, 0, 0, 1.2, 2.1, 1, { finish: 'glass' });
  kit.small(0.45, 0.95, 0.6, 0.025, 0.3, 0.03, 0.9, { finish: 'metal' });
}
