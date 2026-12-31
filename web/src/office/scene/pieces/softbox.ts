import type { Kit, PieceBuilder } from '../kit';
import { tripod } from '../parts/camera/tripod';

function lampHead(kit: Kit): void {
  kit.box(0, -0.35, 0.17, 0.7, 0.7, 0.18, 0.08, { edge: 0.9 });
  kit.box(0, -0.12, -0.02, 0.2, 0.24, 0.22, 0.12, { finish: 'gloss', edge: 0.6 });
  kit.box(0, -0.32, 0.262, 0.64, 0.64, 0.01, 1.25, { finish: 'glow', edge: 0.9 });
}

const softbox: PieceBuilder<'softbox'> = (kit, { clip }) => {
  tripod(kit, 0.75, 0.4, 0);
  kit.cylinder(0, 0.7, 0, 0.014, 0.014, 1.1, 0.6, { finish: 'metal', edge: 0, sides: 8 });
  kit.at({ y: 1.85, pitch: 0.4 }, () => lampHead(kit));
  // falls in front of the lamp
  kit.light({ x: -0.017, z: 0.86, radius: 1.8, strength: 0.75, channel: 'ceiling', clip });
};

export default softbox;
