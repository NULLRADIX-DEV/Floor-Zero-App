import type { Kit } from '../../kit';

const slats = 7;
const slatGap = 0.155;

export function shell(kit: Kit): void {
  kit.box(0, 0, 0, 1.3, 0.06, 1.2, 0.2, { edge: 0.8 });
  kit.box(0, 2.15, 0, 1.3, 0.1, 1.2, 0.2, { edge: 0.95 });
  kit.box(0, 0.06, -0.57, 1.24, 2.1, 0.06, 0.2, { edge: 0.6 });
  for (let slat = 1; slat <= slats; slat += 1) {
    const x = -0.62 + slat * slatGap;
    kit.line([x, 0.1, -0.538], [x, 2.12, -0.538], 0.22, true);
  }
}
