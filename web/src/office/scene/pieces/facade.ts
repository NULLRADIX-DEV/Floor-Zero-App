import type { Kit, PieceBuilder } from '../kit';
import { radiator } from '../parts/facade/radiator';
import { facadeHeight, paneHeight, sillTop, field } from '../parts/facade/field';

const fieldWidth = 1.7;

function frame(kit: Kit, length: number): void {
  const middle = length / 2;
  kit.box(middle, 0, -0.1, length, 0.62, 0.2, 0.14, { edge: 0.8 });
  kit.box(middle, 0.62, -0.06, length, 0.04, 0.3, 0.5, { edge: 0.85 });
  kit.box(middle, facadeHeight - 0.28, -0.1, length, 0.28, 0.2, 0.12, { edge: 0.8 });
}

const post = (kit: Kit, x: number): void => {
  kit.box(x, sillTop, -0.1, 0.09, paneHeight, 0.14, 0.24, { finish: 'metal', edge: 0.55 });
};

const facade: PieceBuilder<'facade'> = (kit, { length }, random) => {
  frame(kit, length);
  const fields = Math.round(length / fieldWidth);
  const width = length / fields;
  for (let index = 0; index < fields; index += 1) {
    const from = index * width;
    post(kit, from);
    field(kit, random, from, width);
    if (index % 3 === 1) radiator(kit, from, width);
  }
  post(kit, length);
};

export default facade;
