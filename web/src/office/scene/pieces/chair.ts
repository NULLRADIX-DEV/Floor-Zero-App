import { BoxGeometry } from 'three';
import type { Kit, PieceBuilder } from '../kit';

const seatHeight = 0.41;

function base(kit: Kit): void {
  for (let index = 0; index < 5; index += 1) {
    const angle = (index / 5) * Math.PI * 2 + 0.3;
    const [across, along] = [Math.cos(angle), Math.sin(angle)];
    kit.at({ x: across * 0.14, y: 0.085, z: along * 0.14, yaw: -angle }, () => {
      kit.add(new BoxGeometry(0.27, 0.025, 0.035), 0.5, { finish: 'metal' });
    });
    kit.ball(across * 0.27, 0.035, along * 0.27, 0.034, 0.08, { sides: 8, steps: 6 });
  }
  kit.cylinder(0, 0.08, 0, 0.03, 0.024, 0.32, 0.5, { finish: 'metal', sides: 10, edge: 0 });
}

function seat(kit: Kit, tone: number): void {
  kit.box(0, 0.39, 0, 0.26, 0.03, 0.24, 0.1, { minor: true, edge: 0.2 });
  const style = { edge: 0.22, crease: 40, minor: true };
  kit.soft(0, seatHeight, 0.01, 0.48, 0.075, 0.46, tone, 0.035, style);
}

function backrest(kit: Kit, tone: number): void {
  const style = { edge: 0.26, crease: 40, minor: true };
  kit.soft(0, 0.1, -0.045, 0.44, 0.52, 0.06, tone, 0.03, style);
  kit.small(0, -0.06, -0.07, 0.05, 0.24, 0.025, 0.35, { finish: 'metal' });
  for (let index = 0; index < 5; index += 1) {
    const height = 0.18 + index * 0.09;
    kit.line([-0.18, height, -0.012], [0.18, height, -0.012], 0.13, true);
  }
  kit.soft(0, 0.66, -0.03, 0.26, 0.12, 0.05, tone, 0.025);
}

function armrest(kit: Kit, side: number): void {
  kit.small(side * 0.27, 0.44, -0.02, 0.025, 0.2, 0.04, 0.3, { finish: 'metal' });
  kit.soft(side * 0.27, 0.64, 0, 0.06, 0.03, 0.25, 0.07, 0.012, { finish: 'matte' });
}

const chair: PieceBuilder<'chair'> = (kit, { tone }) => {
  base(kit);
  seat(kit, tone);
  kit.at({ y: 0.5, z: -0.2, pitch: -0.1 }, () => backrest(kit, tone));
  for (const side of [-1, 1]) armrest(kit, side);
};

export default chair;
