import { between } from '../../random';
import type { PieceBuilder } from '../kit';
import { blades } from '../parts/plant/blades';
import { pot } from '../parts/plant/pot';
import { split } from '../parts/plant/split';
import { tree } from '../parts/plant/tree';

const leavesOf = { blades, split, tree };

const plant: PieceBuilder<'plant'> = (kit, { size, leaf, leafByChance }, random) => {
  if (leafByChance) random();
  kit.at({ yaw: between(random, 0, Math.PI * 2), size }, () => {
    pot(kit, random);
    leavesOf[leaf](kit, random);
  });
};

export default plant;
