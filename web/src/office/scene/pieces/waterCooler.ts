import type { PieceBuilder } from '../kit';

const cabinetHeight = 0.95;

const waterCooler: PieceBuilder<'waterCooler'> = (kit) => {
  kit.box(0, 0, 0, 0.36, cabinetHeight, 0.36, 0.7, { edge: 0.85 });
  // neck and bottle
  kit.cylinder(0, cabinetHeight, 0, 0.1, 0.15, 0.1, 0.5, { finish: 'glass' });
  kit.cylinder(0, 1.03, 0, 0.15, 0.15, 0.34, 0.6, { finish: 'glass', edge: 0.6 });
  // tap niche
  kit.small(0, 0.72, 0.19, 0.2, 0.16, 0.02, 0.1);
};

export default waterCooler;
