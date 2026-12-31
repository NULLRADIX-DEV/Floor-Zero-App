import type { Kit, PieceBuilder } from '../kit';

const seatDepth = 0.86;
const seatWidth = 0.72;
const armWidth = 0.17;

function legs(kit: Kit, width: number): void {
  for (const side of [-1, 1])
    for (const end of [-1, 1])
      kit.cylinder(side * (width / 2 - 0.12), 0, end * 0.32, 0.018, 0.025, 0.13, 0.5, {
        finish: 'metal',
        sides: 10,
      });
}

function cushions(kit: Kit, width: number, tone: number): void {
  const count = Math.round(width / seatWidth);
  const share = (width - 0.36) / count;
  for (let index = 0; index < count; index += 1) {
    const x = -width / 2 + 0.18 + share * (index + 0.5);
    const style = { edge: 0.3, crease: 34, minor: true };
    kit.soft(x, 0.3, 0.06, share - 0.015, 0.16, 0.66, tone, 0.055, style);
    kit.at({ x, y: 0.42, z: -0.27, pitch: -0.16 }, () =>
      kit.soft(0, 0, 0, share - 0.02, 0.42, 0.17, tone, 0.06, style),
    );
  }
}

function arms(kit: Kit, width: number, tone: number): void {
  for (const side of [-1, 1])
    kit.soft(side * (width / 2 - 0.085), 0.2, 0, armWidth, 0.42, seatDepth, tone * 0.9, 0.06, {
      edge: 0.42,
      crease: 40,
    });
}

function pillows(kit: Kit, width: number): void {
  kit.at({ x: -width / 2 + 0.4, y: 0.5, z: -0.08, yaw: 0.4, pitch: -0.35 }, () =>
    kit.soft(0, 0, 0, 0.36, 0.34, 0.13, 0.75, 0.06),
  );
  kit.at({ x: width / 2 - 0.42, y: 0.5, z: -0.1, yaw: -0.3, pitch: -0.3 }, () =>
    kit.soft(0, 0, 0, 0.34, 0.32, 0.12, 0.1, 0.06, { edge: 0.2 }),
  );
}

const sofa: PieceBuilder<'sofa'> = (kit, { width, tone }) => {
  legs(kit, width);
  kit.soft(0, 0.12, 0, width, 0.2, seatDepth, tone * 0.8, 0.05, { edge: 0.4, crease: 40 });
  cushions(kit, width, tone);
  arms(kit, width, tone);
  pillows(kit, width);
};

export default sofa;
