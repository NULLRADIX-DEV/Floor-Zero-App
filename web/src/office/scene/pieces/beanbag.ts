import type { Kit, PieceBuilder, Vec3 } from '../kit';

interface Bag {
  radius: number;
  height: number;
  squash: Vec3;
  cushion: { radius: number; height: number; squash: Vec3; tone?: number };
}

const bags: Record<'small' | 'large', Bag> = {
  small: {
    radius: 0.42,
    height: 0.25,
    squash: [1, 0.66, 1],
    cushion: { radius: 0.27, height: 0.44, squash: [1, 0.75, 1] },
  },
  large: {
    radius: 0.46,
    height: 0.3,
    squash: [1, 0.72, 1],
    cushion: { radius: 0.32, height: 0.52, squash: [1, 0.7, 0.8], tone: 0.28 },
  },
};

function sack(
  kit: Kit,
  [x, y, z]: Vec3,
  radius: number,
  squash: Vec3,
  tone: number,
  [sides, steps]: readonly [number, number],
): void {
  kit.ball(x, y, z, radius, tone, { finish: 'cloth', stretch: squash, sides, steps });
}

const beanbag: PieceBuilder<'beanbag'> = (kit, { size, tone, lean }) => {
  const { radius, height, squash, cushion } = bags[size];
  sack(kit, [0, height, 0], radius, squash, tone, [22, 14]);
  const top: Vec3 = [lean.x, cushion.height, lean.z];
  sack(kit, top, cushion.radius, cushion.squash, cushion.tone ?? tone, [18, 12]);
};

export default beanbag;
