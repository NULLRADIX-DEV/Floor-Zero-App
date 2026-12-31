import { between } from '../../random';
import type { Kit, PieceBuilder } from '../kit';

const footRestHeight = 0.28;
const seatHeight = 0.66;

function footRest(kit: Kit): void {
  const chrome = { finish: 'metal' } as const;
  kit.ring(0, footRestHeight, 0, 0.14, 0.009, 0.7, { ...chrome, turn: [Math.PI / 2, 0, 0] });
  for (let index = 0; index < 3; index += 1)
    kit.at({ y: footRestHeight, yaw: (index * Math.PI * 2) / 3 }, () => {
      const spoke = [
        [0, 0, 0],
        [0, 0, 0.14],
      ] as const;
      kit.tube(spoke, 0.007, 0.6, { ...chrome, steps: 2 });
    });
}

const stool: PieceBuilder<'stool'> = (kit, { tone }, random) => {
  kit.at({ yaw: between(random, 0, 1) }, () => {
    kit.cylinder(0, 0, 0, 0.19, 0.17, 0.015, 0.5, { finish: 'metal', sides: 26 });
    kit.cylinder(0, 0.015, 0, 0.022, 0.022, seatHeight, 0.6, {
      finish: 'metal',
      edge: 0,
      sides: 12,
    });
    footRest(kit);
    kit.cylinder(0, seatHeight, 0, 0.17, 0.185, 0.065, tone, {
      finish: 'cloth',
      edge: 0.6,
      minor: false,
      sides: 28,
    });
  });
};

export default stool;
