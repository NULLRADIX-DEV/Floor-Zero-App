import type { Kit, PieceBuilder } from '../kit';
import { fillRow } from '../parts/shelf/row';

const depth = 0.32;

function carcass(kit: Kit, width: number, height: number, rows: number): void {
  for (const side of [-1, 1])
    kit.box(side * (width / 2 - 0.012), 0, 0, 0.024, height, depth, 0.22, { edge: 0.6 });
  kit.box(0, 0.04, -depth / 2 + 0.006, width - 0.04, height - 0.04, 0.01, 0.1, { edge: 0 });
  for (let index = 0; index <= rows; index += 1) {
    const top = index === rows;
    const y = 0.04 + (index * (height - 0.062)) / rows;
    const style = { edge: top ? 0.6 : 0.35, minor: !top };
    kit.box(0, y, 0, width - 0.048, 0.022, depth - 0.01, 0.24, style);
  }
}

const shelf: PieceBuilder<'shelf'> = (kit, { width, height, rows, full }, random) => {
  carcass(kit, width, height, rows);
  const step = (height - 0.062) / rows;
  for (let index = 0; index < rows; index += 1) {
    const floor = 0.062 + index * step;
    fillRow(kit, random, { width, floor, height: step - 0.05, full });
  }
};

export default shelf;
