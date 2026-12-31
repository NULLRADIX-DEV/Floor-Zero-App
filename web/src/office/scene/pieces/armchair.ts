import type { Kit, PieceBuilder } from '../kit';

const tone = 0.34;

function side(kit: Kit, direction: number): void {
  kit.soft(direction * 0.32, 0.3, 0.02, 0.1, 0.28, 0.62, 0.3, 0.04);
  for (const end of [-1, 1])
    kit.cylinder(direction * 0.28, 0, end * 0.26, 0.014, 0.02, 0.17, 0.6, {
      finish: 'metal',
      sides: 8,
      edge: 0,
    });
}

const armchair: PieceBuilder<'armchair'> = (kit) => {
  const style = { edge: 0.3, crease: 40 };
  kit.soft(0, 0.16, 0, 0.72, 0.26, 0.68, tone, 0.08, style);
  kit.soft(0, 0.38, -0.28, 0.72, 0.42, 0.14, tone, 0.06, style);
  side(kit, -1);
  side(kit, 1);
};

export default armchair;
