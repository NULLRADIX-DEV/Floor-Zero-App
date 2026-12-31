import type { PieceBuilder } from '../kit';

const seatHeight = 0.4;

const bench: PieceBuilder<'bench'> = (kit) => {
  kit.box(0, seatHeight, 0, 1.9, 0.06, 0.42, 0.6, { edge: 0.9 });
  for (const side of [-1, 1])
    kit.box(side * 0.75, 0, 0, 0.05, seatHeight, 0.36, 0.3, { finish: 'metal', edge: 0.5 });
};

export default bench;
