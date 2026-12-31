import type { Kit, PieceBuilder } from '../kit';
import { unit } from '../parts/rack/unit';

const height = 2.05;
const units = 20;

function cabinet(kit: Kit): void {
  kit.box(0, 0, 0, 0.6, height, 0.8, 0.055, { finish: 'gloss', edge: 0.62 });
  for (const side of [-1, 1])
    kit.small(side * 0.265, 0.08, 0.401, 0.02, 1.9, 0.012, 0.3, { finish: 'metal' });
}

function roofSlots(kit: Kit): void {
  for (let index = 0; index < 6; index += 1) {
    const x = -0.24 + index * 0.096;
    kit.line([x, height + 0.002, -0.3], [x, height + 0.002, 0.3], 0.25, true);
  }
}

const rack: PieceBuilder<'rack'> = (kit, _piece, random) => {
  cabinet(kit);
  for (let index = 0; index < units; index += 1) unit(kit, random, 0.09 + index * 0.094);
  roofSlots(kit);
};

export default rack;
