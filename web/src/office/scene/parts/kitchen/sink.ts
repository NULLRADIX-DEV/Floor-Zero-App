import type { Kit } from '../../kit';

// basin with tap, the origin lies on the worktop
export function sink(kit: Kit): void {
  kit.box(0, -0.005, 0, 0.62, 0.008, 0.42, 0.06, { finish: 'metal', edge: 0.7 });
  const spout = [
    [0, 0, -0.22],
    [0, 0.28, -0.22],
    [0, 0.34, -0.12],
    [0, 0.26, -0.02],
  ] as const;
  kit.tube(spout, 0.014, 0.8, { finish: 'metal' });
  kit.small(0.1, 0, -0.22, 0.02, 0.07, 0.02, 0.8, { finish: 'metal' });
}
