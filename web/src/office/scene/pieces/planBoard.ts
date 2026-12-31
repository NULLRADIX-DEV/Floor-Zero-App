import { CylinderGeometry } from 'three';
import type { Kit, PieceBuilder } from '../kit';

function pens(kit: Kit): void {
  for (let index = 0; index < 4; index += 1) {
    kit.at({ x: -0.6 + index * 0.3, y: 0.75, z: 0.09 }, () => {
      const pen = new CylinderGeometry(0.01, 0.01, 0.13, 8);
      kit.add(pen, index % 2 ? 0.1 : 0.9, { turn: [0, 0, Math.PI / 2] });
    });
  }
}

// the written surface is drawn elsewhere, this is what holds it
const planBoard: PieceBuilder<'planBoard'> = (kit, { clip }) => {
  kit.box(0, 0.78, 0, 4.3, 1.86, 0.05, 0.4, { finish: 'metal', edge: 1 });
  kit.small(0, 0.72, 0.08, 3, 0.02, 0.1, 0.6, { finish: 'metal' });
  pens(kit);
  for (const side of [-1, 1])
    kit.box(side * 1.9, 0, 0, 0.05, 0.8, 0.05, 0.4, { finish: 'metal', edge: 0.4 });
  kit.light({
    x: 0,
    z: 0.6,
    radius: 2.4,
    stretch: 1.3,
    strength: 0.62,
    channel: 'ceiling',
    clip,
  });
};

export default planBoard;
