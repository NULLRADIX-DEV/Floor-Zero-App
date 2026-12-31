import type { Kit, PieceBuilder } from '../kit';
import { computer } from '../parts/planningTable/computer';
import { papers } from '../parts/planningTable/papers';
import { mug } from '../small';

const tableTop = 0.765;
const legHeight = 0.72;

function table(kit: Kit): void {
  kit.box(0, legHeight, 0, 3.2, tableTop - legHeight, 1.25, 0.46, { edge: 1 });
  for (const side of [-1, 1]) kit.box(side * 1.1, 0, 0, 0.1, legHeight, 0.7, 0.2, { edge: 0.5 });
}

const planningTable: PieceBuilder<'planningTable'> = (kit, _, random) => {
  table(kit);
  kit.at({ x: -0.8, y: tableTop, z: 0.3, yaw: 0.3 }, () => computer(kit));
  papers(kit, random, tableTop);
  mug(kit, 1.1, tableTop, 0.35);
  mug(kit, 0.6, tableTop, -0.4, 0.2);
  mug(kit, -1.2, tableTop, -0.3, 0.8);
};

export default planningTable;
