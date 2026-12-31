import type { PieceBuilder } from '../kit';

const printer: PieceBuilder<'printer'> = (kit) => {
  kit.box(0, 0, 0, 0.8, 0.62, 0.5, 0.3, { edge: 0.7 });
  kit.box(0, 0.62, 0, 0.62, 0.34, 0.46, 0.5, { edge: 0.85 });
  // paper tray and display
  kit.small(0, 0.74, 0.24, 0.44, 0.03, 0.16, 0.8);
  kit.small(0.2, 0.9, 0.2, 0.12, 0.05, 0.08, 0.1, { finish: 'gloss' });
};

export default printer;
