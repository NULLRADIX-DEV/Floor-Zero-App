import type { PieceBuilder } from '../kit';
import { locker } from '../parts/lockers/locker';

const count = 4;

const lockers: PieceBuilder<'lockers'> = (kit) => {
  for (let index = 0; index < count; index += 1)
    kit.at({ x: -0.78 + index * 0.52 }, () => locker(kit));
};

export default lockers;
