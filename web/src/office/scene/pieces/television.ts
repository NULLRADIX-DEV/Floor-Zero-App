import type { Kit, PieceBuilder } from '../kit';

function board(kit: Kit): void {
  kit.box(0, 0.12, 0, 2.3, 0.36, 0.4, 0.18, { edge: 0.75 });
  for (let index = 1; index < 4; index += 1) {
    const x = -1.15 + index * 0.575;
    kit.line([x, 0.14, 0.201], [x, 0.46, 0.201], 0.4, true);
  }
}

function set(kit: Kit): void {
  kit.box(0, 0.62, -0.05, 1.75, 1, 0.05, 0.03, { finish: 'gloss', edge: 0.95 });
  kit.small(0, 0.48, -0.05, 0.5, 0.14, 0.06, 0.2);
  kit.screen('film', 0, 1.12, -0.022, 1.7, 0.95);
}

function speaker(kit: Kit, x: number): void {
  kit.box(x, 0.48, 0, 0.2, 0.55, 0.22, 0.08, { finish: 'gloss', edge: 0.6 });
  for (const [y, radius] of [
    [0.62, 0.07],
    [0.84, 0.045],
  ] as const)
    kit.ring(x, y, 0.112, radius, 0.008, 0.5, { finish: 'metal' });
}

const television: PieceBuilder<'television'> = (kit) => {
  board(kit);
  set(kit);
  for (const side of [-1, 1]) speaker(kit, side * 0.98);
  kit.soft(0.55, 0.48, 0.05, 0.16, 0.05, 0.1, 0.7, 0.02);
  kit.light({ x: 0, z: 1.2, radius: 2, strength: 0.75, channel: 'screen' });
};

export default television;
