import type { Random } from '../../random';
import type { Kit, PieceBuilder } from '../kit';
import { books, mug } from '../small';

const topThickness = 0.03;

function table(kit: Kit, radius: number, height: number, tone: number): void {
  const top = height - topThickness;
  kit.cylinder(0, top, 0, radius, radius, topThickness, tone, {
    edge: 0.8,
    minor: false,
    sides: 44,
  });
  kit.cylinder(0, 0.02, 0, 0.035, 0.03, height - 0.05, 0.5, { finish: 'metal', edge: 0 });
  kit.cylinder(0, 0, 0, radius * 0.55, radius * 0.5, 0.02, 0.4, { finish: 'metal', sides: 32 });
}

const things = {
  none: () => {},
  lounge: (kit: Kit, random: Random) => {
    books(kit, random, -0.2, 0, 0.1, 3, 0.4);
    mug(kit, 0.2, 0, -0.15, 0.9);
    mug(kit, 0.05, 0, 0.28, 0.25);
  },
  meeting: (kit: Kit, random: Random) => {
    books(kit, random, 0.1, 0, 0.1, 3);
    mug(kit, -0.2, 0, 0.1);
  },
};

const roundTable: PieceBuilder<'roundTable'> = (kit, piece, random) => {
  table(kit, piece.radius, piece.height, piece.tone);
  kit.at({ y: piece.height }, () => things[piece.things](kit, random));
};

export default roundTable;
