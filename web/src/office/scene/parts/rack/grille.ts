import type { Kit } from '../../kit';

export function grille(kit: Kit, y: number): void {
  for (let index = 0; index < 12; index += 1) {
    const x = -0.2 + index * 0.036;
    kit.line([x, y + 0.01, 0.414], [x, y + 0.074, 0.414], 0.14, true);
  }
}
