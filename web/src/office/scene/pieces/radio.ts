import type { Kit, PieceBuilder } from '../kit';

const boardHeight = 0.74;

function board(kit: Kit): void {
  kit.box(0, 0, 0, 0.9, boardHeight, 0.38, 0.2, { edge: 0.7 });
  kit.line([0, 0.05, 0.191], [0, 0.7, 0.191], 0.4);
}

function receiver(kit: Kit): void {
  kit.box(-0.12, boardHeight, 0, 0.46, 0.26, 0.18, 0.5, { edge: 0.9 });
  for (let index = 0; index < 9; index += 1) {
    const x = -0.32 + index * 0.022;
    kit.line([x, 0.78, 0.092], [x, 0.96, 0.092], 0.5, true);
  }
  kit.ball(0.02, 0.88, 0.09, 0.04, 0.85, { finish: 'metal', stretch: [1, 1, 0.4] });
  const aerial = [
    [0.08, 1, -0.05],
    [0.2, 1.3, -0.08],
    [0.28, 1.5, -0.1],
  ] as const;
  kit.tube(aerial, 0.004, 0.9, { finish: 'metal' });
}

const radio: PieceBuilder<'radio'> = (kit) => {
  board(kit);
  receiver(kit);
  kit.box(0.32, boardHeight, 0, 0.12, 0.2, 0.14, 0.1, { finish: 'gloss' });
};

export default radio;
