import type { PieceBuilder } from '../kit';

const chainEnds = [
  [-0.1, 0],
  [0.1, 0],
  [0, 0.1],
  [0, -0.1],
] as const;

// the post stands aside, the bag hangs at the origin
const bagFrame: PieceBuilder<'bagFrame'> = (kit) => {
  kit.box(-0.62, 0, 0, 0.09, 2.5, 0.09, 0.4, { finish: 'metal', edge: 0.7 });
  kit.box(-0.2, 2.44, 0, 0.95, 0.07, 0.07, 0.4, { finish: 'metal', edge: 0.7 });
  kit.box(-0.55, 0, 0, 0.35, 0.03, 0.9, 0.4, { finish: 'metal', edge: 0.6 });
  for (const [x, z] of chainEnds) kit.line([0, 2.42, 0], [x, 1.95, z], 0.7);
};

export default bagFrame;
