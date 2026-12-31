import type { PieceBuilder } from '../kit';
import { tripod } from '../parts/camera/tripod';

const lensHeight = 1.275;

const camera: PieceBuilder<'camera'> = (kit) => {
  tripod(kit, 1.15, 0.36, 0.5);
  kit.box(0, 1.2, 0, 0.13, 0.15, 0.24, 0.08, { finish: 'gloss', edge: 0.8 });
  kit.ball(0, lensHeight, 0.15, 0.055, 0.1, { finish: 'gloss', stretch: [1, 1, 1.4] });
  kit.ring(0, lensHeight, 0.22, 0.05, 0.006, 0.7, { finish: 'metal' });
  kit.small(-0.1, 1.24, -0.03, 0.02, 0.1, 0.13, 0.3);
};

export default camera;
