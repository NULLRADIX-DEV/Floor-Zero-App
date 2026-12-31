import type { PieceBuilder } from '../kit';

const radius = 0.17;
const length = 1.05;

// hangs down from the origin
const bag: PieceBuilder<'bag'> = (kit) => {
  kit.cylinder(0, -length, 0, radius, radius, length, 0.3, {
    finish: 'cloth',
    sides: 26,
    minor: false,
  });
  for (const y of [-0.3, -0.75])
    kit.ring(0, y, 0, radius + 0.001, 0.006, 0.8, { turn: [Math.PI / 2, 0, 0] });
};

export default bag;
