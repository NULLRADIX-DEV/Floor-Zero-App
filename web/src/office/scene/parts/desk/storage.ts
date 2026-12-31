import type { Kit } from '../../kit';

function drawer(kit: Kit, index: number): void {
  kit.small(0, 0.075 + index * 0.18, -0.255, 0.33, 0.165, 0.012, 0.24);
  kit.small(0, 0.15 + index * 0.18, -0.268, 0.12, 0.012, 0.014, 0.75, { finish: 'metal' });
}

export function drawers(kit: Kit): void {
  kit.box(0, 0.05, 0, 0.36, 0.56, 0.5, 0.2, { edge: 0.42 });
  for (let index = 0; index < 3; index += 1) drawer(kit, index);
  for (const x of [-1, 1])
    for (const z of [-1, 1]) kit.ball(x * 0.14, 0.025, z * 0.2, 0.025, 0.1, { sides: 8, steps: 6 });
}

export function tower(kit: Kit): void {
  kit.box(0, 0.02, 0, 0.19, 0.42, 0.42, 0.06, { finish: 'gloss', edge: 0.5 });
  for (let index = 0; index < 9; index += 1) {
    const y = 0.07 + index * 0.035;
    kit.line([-0.07, y, -0.212], [0.07, y, -0.212], 0.25, true);
  }
  kit.ball(0.06, 0.41, -0.212, 0.007, 2.2, { finish: 'glow', sides: 6, steps: 5 });
}
