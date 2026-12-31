import type { Kit, PieceBuilder } from '../kit';

const ceiling = 3;

function shade(kit: Kit, radius: number): void {
  const profile = [
    [0.02, 0.22],
    [0.035, 0.2],
    [radius * 0.5, 0.12],
    [radius, 0],
    [radius * 0.96, 0],
    [radius * 0.45, 0.105],
    [0.015, 0.19],
  ] as const;
  kit.turned(profile, 0, 0, 0, 0.12, { finish: 'gloss', edge: 0.8, crease: 50, sides: 30 });
}

const pendant: PieceBuilder<'pendant'> = (kit, { height, radius, strength, reach, clip }) => {
  kit.at({ y: height }, () => {
    kit.line([0, 0.22, 0], [0, ceiling - height, 0], 0.3);
    shade(kit, radius);
    kit.ball(0, 0.045, 0, radius * 0.3, 2.6, { finish: 'glow' });
    kit.cone(0, -0.005, 0, radius * 0.85, radius * 3, height - 0.85);
  });
  kit.light({ x: 0, z: 0, radius: reach, strength, channel: 'ceiling', clip });
};

export default pendant;
