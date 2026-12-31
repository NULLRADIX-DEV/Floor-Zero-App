import type { PieceBuilder } from '../kit';

// height and radius of each driver
const drivers = [
  [0.3, 0.1],
  [0.56, 0.1],
  [0.78, 0.045],
] as const;

const speaker: PieceBuilder<'speaker'> = (kit) => {
  kit.box(0, 0, 0, 0.3, 0.95, 0.3, 0.07, { finish: 'gloss', edge: 0.7 });
  for (const [height, radius] of drivers) {
    kit.ring(0, height, 0.152, radius, 0.01, 0.5, { finish: 'metal' });
    kit.ball(0, height, 0.14, radius * 0.7, 0.15, { stretch: [1, 1, 0.3] });
  }
};

export default speaker;
