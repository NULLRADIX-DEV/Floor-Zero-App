import { floorSize } from '../../floor/rooms';
import type { PieceBuilder } from '../kit';

const thickness = 0.34;

// the plate under the office and its two low walls towards the viewer
const slab: PieceBuilder<'slab'> = (kit) => {
  const { width, depth } = floorSize;
  kit.box(width / 2, -0.35, depth / 2, width + 0.5, thickness, depth + 0.5, 0.09, { edge: 0.9 });
  kit.box(width / 2, 0, depth + 0.06, width, thickness, 0.12, 0.2, { edge: 0.95 });
  kit.box(width + 0.06, 0, depth / 2, 0.12, thickness, depth, 0.2, { edge: 0.95 });
};

export default slab;
