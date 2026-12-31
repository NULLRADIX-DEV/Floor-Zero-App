import { between } from '../../random';
import type { PieceBuilder } from '../kit';

const height = 2.35;
const cables = 9;

const serverTray: PieceBuilder<'serverTray'> = (kit, _piece, random) => {
  kit.box(0, height, 0, 4.6, 0.05, 0.4, 0.3, { finish: 'metal', edge: 0.5 });
  for (let index = 0; index < cables; index += 1) {
    const offset = index * 0.035;
    const run = [
      [-2.1, 2.44, -0.15 + offset],
      [-0.4, 2.43, -0.13 + offset],
      [2, 2.42, -0.15 + offset],
    ] as const;
    kit.tube(run, 0.012, between(random, 0.06, 0.4), { steps: 6, sides: 4 });
  }
};

export default serverTray;
