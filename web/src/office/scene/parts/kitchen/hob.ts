import type { Kit } from '../../kit';

const plates = [
  [-0.15, -0.12, 0.09],
  [0.15, -0.12, 0.07],
  [-0.15, 0.12, 0.07],
  [0.15, 0.12, 0.09],
] as const;

function pot(kit: Kit): void {
  kit.cylinder(0, 0, 0, 0.1, 0.1, 0.12, 0.55, { finish: 'metal', minor: false });
  kit.cylinder(0, 0.12, 0, 0.102, 0.09, 0.012, 0.6, { finish: 'metal' });
  kit.ball(0, 0.145, 0, 0.014, 0.1);
  const handle = [
    [0.1, 0.09, 0],
    [0.2, 0.1, 0.05],
    [0.27, 0.1, 0.09],
  ] as const;
  kit.tube(handle, 0.01, 0.1);
}

// glass plate with a pot, the origin lies on the worktop
export function hob(kit: Kit): void {
  kit.box(0, -0.001, 0, 0.6, 0.006, 0.5, 0.03, { finish: 'gloss', edge: 0.6 });
  for (const [x, z, radius] of plates)
    kit.ring(x, 0.007, z, radius, 0.003, 0.5, { turn: [Math.PI / 2, 0, 0], steps: 4 });
  kit.at({ x: -0.15, y: 0.007, z: -0.12 }, () => pot(kit));
}
