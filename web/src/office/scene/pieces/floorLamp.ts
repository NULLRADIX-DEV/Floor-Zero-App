import type { PieceBuilder } from '../kit';

const shadeBottom = 1.42;

const floorLamp: PieceBuilder<'floorLamp'> = (kit) => {
  kit.cylinder(0, 0, 0, 0.16, 0.16, 0.02, 0.4, { finish: 'metal' });
  kit.cylinder(0, 0.02, 0, 0.012, 0.012, 1.5, 0.6, { finish: 'metal', edge: 0, sides: 8 });
  kit.cylinder(0, shadeBottom, 0, 0.2, 0.14, 0.28, 1.1, {
    finish: 'glow',
    open: true,
    edge: 0.8,
    minor: false,
  });
};

export default floorLamp;
