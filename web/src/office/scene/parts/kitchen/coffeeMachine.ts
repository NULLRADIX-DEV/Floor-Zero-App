import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';
import { mug } from '../../small';

function body(kit: Kit): void {
  kit.box(0, 0, -0.08, 0.46, 0.42, 0.3, 0.28, { finish: 'metal', edge: 0.85 });
  kit.box(0, 0.3, 0.1, 0.46, 0.12, 0.12, 0.34, { finish: 'metal', edge: 0.8 });
  kit.box(0, 0, 0.12, 0.46, 0.03, 0.2, 0.3, { finish: 'metal', edge: 0.6 });
  for (let index = 0; index < 8; index += 1) {
    const x = -0.2 + index * 0.057;
    kit.line([x, 0.032, 0.03], [x, 0.032, 0.21], 0.3, true);
  }
}

function spout(kit: Kit, x: number): void {
  kit.cylinder(x, 0.24, 0.13, 0.03, 0.036, 0.06, 0.7, { finish: 'metal', sides: 14 });
  const handle = [
    [x, 0.27, 0.16],
    [x, 0.262, 0.28],
  ] as const;
  kit.tube(handle, 0.012, 0.08);
  mug(kit, x, 0.032, 0.13, 0.9);
}

// the first button is lit
function buttons(kit: Kit): void {
  for (let index = 0; index < 4; index += 1) {
    const lit = index === 0;
    kit.ball(-0.12 + index * 0.08, 0.37, 0.163, 0.012, lit ? 2.2 : 0.8, {
      finish: lit ? 'glow' : 'gloss',
      sides: 8,
      steps: 6,
    });
  }
}

export function coffeeMachine(kit: Kit, random: Random): void {
  body(kit);
  for (const side of [-1, 1]) spout(kit, side * 0.11);
  buttons(kit);
  for (let index = 0; index < 6; index += 1) {
    const x = -0.17 + (index % 3) * 0.11;
    const z = -0.14 + Math.floor(index / 3) * 0.12;
    mug(kit, x, 0.425, z, between(random, 0.4, 0.95));
  }
  const hose = [
    [0.2, 0.28, 0.1],
    [0.25, 0.2, 0.14],
    [0.24, 0.08, 0.15],
  ] as const;
  kit.tube(hose, 0.007, 0.8, { finish: 'metal' });
}
