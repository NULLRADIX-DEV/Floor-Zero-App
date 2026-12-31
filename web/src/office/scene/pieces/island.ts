import { between, type Random } from '../../random';
import type { Kit, PieceBuilder } from '../kit';
import { mug } from '../small';

const barHeight = 1.01;

const footRail = [
  [-1.5, 0.22, 0.42],
  [0, 0.22, 0.42],
  [1.5, 0.22, 0.42],
] as const;

function bar(kit: Kit): void {
  kit.box(0, 0, 0, 3.2, 0.96, 0.6, 0.13, { edge: 0.6 });
  for (let index = 1; index < 16; index += 1) {
    const x = -1.6 + index * 0.2;
    kit.line([x, 0.03, 0.301], [x, 0.93, 0.301], 0.24, true);
  }
  kit.box(0, 0.96, 0.06, 3.5, 0.05, 0.92, 0.42, { finish: 'gloss', edge: 1 });
  kit.tube(footRail, 0.014, 0.7, { finish: 'metal', steps: 2 });
}

function tray(kit: Kit, random: Random): void {
  kit.box(0, 0, 0, 0.36, 0.02, 0.24, 0.5);
  for (let index = 0; index < 5; index += 1) {
    const z = between(random, -0.03, 0.03);
    kit.soft(-0.12 + index * 0.06, 0.02, z, 0.045, 0.05, 0.12, 0.65, 0.02);
  }
}

const island: PieceBuilder<'island'> = (kit, _, random) => {
  bar(kit);
  mug(kit, -0.9, barHeight, 0.1, 0.3);
  mug(kit, 0.75, barHeight, 0.2, 0.9);
  kit.at({ x: 0.1, y: barHeight, yaw: 0.3 }, () => tray(kit, random));
};

export default island;
