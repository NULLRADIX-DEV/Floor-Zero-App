import type { Kit } from '../../kit';

function arm(kit: Kit): void {
  const style = { finish: 'metal', steps: 8 } as const;
  kit.tube(
    [
      [0, 0.02, 0],
      [0, 0.2, 0.06],
      [0, 0.38, 0.1],
    ],
    0.008,
    0.55,
    style,
  );
  kit.ball(0, 0.38, 0.1, 0.014, 0.6, { finish: 'metal', sides: 8 });
  kit.tube(
    [
      [0, 0.38, 0.1],
      [0, 0.47, -0.06],
      [0, 0.5, -0.2],
    ],
    0.008,
    0.55,
    style,
  );
}

const shade = [
  [0.022, 0.07],
  [0.03, 0.06],
  [0.095, -0.035],
  [0.1, -0.04],
  [0.09, -0.036],
  [0.024, 0.054],
] as const;

export function lamp(kit: Kit, owner: string): void {
  kit.cylinder(0, 0, 0, 0.075, 0.07, 0.018, 0.14, { finish: 'gloss' });
  arm(kit);
  kit.turned(shade, 0, 0.47, -0.22, 0.72, { finish: 'gloss', edge: 0.55, crease: 50 });
  kit.ball(0, 0.45, -0.22, 0.028, 2.4, { finish: 'glow', sides: 10 });
  kit.cone(0, 0.435, -0.22, 0.085, 0.33, 0.43);
  kit.light({ x: 0, z: -0.22, radius: 0.85, strength: 0.92, channel: 'lamp', owner });
}
