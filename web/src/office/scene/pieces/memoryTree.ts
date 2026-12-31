import type { PieceBuilder } from '../kit';
import { basin } from '../parts/memoryTree/basin';
import { crown } from '../parts/memoryTree/crown';

const memoryTree: PieceBuilder<'memoryTree'> = (kit, _piece, random) => {
  basin(kit, random);
  crown(kit, random);
  kit.light({ x: 0, z: 0, radius: 2.6, strength: 0.85, channel: 'ceiling' });
};

export default memoryTree;
