import type { Kit } from '../../kit';

const ribs = 14;

export function radiator(kit: Kit, from: number, width: number): void {
  kit.box(from + width / 2, 0.1, 0.06, width * 0.8, 0.4, 0.08, 0.5, { edge: 0.45 });
  for (let index = 1; index < ribs; index += 1) {
    const x = from + width * 0.1 + (index * width * 0.8) / ribs;
    kit.line([x, 0.12, 0.102], [x, 0.48, 0.102], 0.22, true);
  }
}
