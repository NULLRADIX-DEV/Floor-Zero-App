import type { PieceBuilder, Vec3 } from '../kit';

const halfWidth = 0.2;
const rungGap = 0.29;
const rungs = 7;
const foot = 0.32;
const top: Vec3 = [0, 2.3, -0.2];

const ladder: PieceBuilder<'ladder'> = (kit) => {
  const style = { finish: 'metal', steps: 2 } as const;
  for (const side of [-1, 1]) {
    const x = side * halfWidth;
    kit.tube(
      [
        [x, 0, foot],
        [x, top[1], top[2]],
      ],
      0.018,
      0.7,
      style,
    );
  }
  for (let index = 1; index <= rungs; index += 1) {
    const y = index * rungGap;
    const z = foot - index * 0.066;
    kit.tube(
      [
        [-halfWidth, y, z],
        [halfWidth, y, z],
      ],
      0.012,
      0.7,
      style,
    );
  }
};

export default ladder;
