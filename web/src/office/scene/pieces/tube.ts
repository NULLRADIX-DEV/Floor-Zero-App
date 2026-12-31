import type { PieceBuilder } from '../kit';

const hangsAt = 2.55;

const tube: PieceBuilder<'tube'> = (kit, { length, strength, clip }) => {
  kit.at({ y: hangsAt }, () => {
    kit.box(0, 0, 0, length, 0.03, 0.05, 0.4, { finish: 'metal', edge: 0.5 });
    kit.box(0, -0.006, 0, length - 0.06, 0.008, 0.04, 2.1, { finish: 'glow', edge: 0 });
    for (const side of [-1, 1]) {
      const x = side * length * 0.4;
      kit.line([x, 0.05, 0], [x, 0.75, 0], 0.25);
    }
  });
  const stretch = 1 + length / 4.2;
  kit.light({ x: 0, z: 0, radius: 2.5, stretch, strength, channel: 'ceiling', clip });
};

export default tube;
