import type { PieceBuilder } from '../kit';
import { fittings } from '../parts/phoneBooth/fittings';
import { glazing } from '../parts/phoneBooth/glazing';
import { shell } from '../parts/phoneBooth/shell';

const phoneBooth: PieceBuilder<'phoneBooth'> = (kit) => {
  shell(kit);
  glazing(kit);
  fittings(kit);
  kit.light({ x: 0, z: 0, radius: 1.35, strength: 0.85, channel: 'ceiling' });
};

export default phoneBooth;
