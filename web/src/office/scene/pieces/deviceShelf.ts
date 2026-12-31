import type { PieceBuilder } from '../kit';
import { device } from '../parts/deviceShelf/device';

const shelfHeight = 0.9;
const devices = 9;
const widths = [0.08, 0.16, 0.22];
const heights = [0.16, 0.22, 0.3];

const deviceShelf: PieceBuilder<'deviceShelf'> = (kit, piece, random) => {
  kit.box(0, 0, 0, 2.2, shelfHeight, 0.4, 0.2, { edge: 0.7 });
  for (let index = 0; index < devices; index += 1) {
    kit.at({ x: -0.95 + index * 0.235, y: shelfHeight, pitch: -0.22 }, () =>
      device(kit, random, widths[index % 3]!, heights[index % 3]!),
    );
  }
};

export default deviceShelf;
