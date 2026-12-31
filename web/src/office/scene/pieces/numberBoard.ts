import type { PieceBuilder } from '../kit';

// the written surface is drawn elsewhere, this is what holds it
const numberBoard: PieceBuilder<'numberBoard'> = (kit) => {
  kit.box(0, 1.2, 0, 3.7, 1.12, 0.07, 0.04, { finish: 'gloss', edge: 1 });
  for (const side of [-1, 1])
    kit.box(side * 1.5, 0, -0.02, 0.06, 1.2, 0.06, 0.4, { finish: 'metal', edge: 0.5 });
  kit.light({ x: 0, z: 0.65, radius: 1.9, stretch: 1.3, strength: 0.6, channel: 'screen' });
};

export default numberBoard;
