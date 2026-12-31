import type { Kit } from '../../kit';

export const surface = 0.743;
export const depth = 0.8;

function leg(kit: Kit, x: number): void {
  const style = { finish: 'metal', edge: 0.3 } as const;
  kit.box(x, 0.02, 0, 0.045, 0.68, 0.045, 0.5, style);
  kit.box(x, 0, 0, 0.05, 0.022, 0.7, 0.5, style);
  kit.small(x, 0.68, 0, 0.045, 0.02, 0.6, 0.5, { finish: 'metal' });
}

function cableTray(kit: Kit, width: number): void {
  kit.small(0, 0.5, 0.2, width - 0.24, 0.05, 0.03, 0.3, { finish: 'metal' });
  for (let index = 0; index < 4; index += 1)
    kit.tube(
      [
        [-0.1 + index * 0.06, 0.74, 0.3],
        [-0.12 + index * 0.05, 0.56, 0.28],
        [-0.4 + index * 0.1, 0.5, 0.22],
        [-0.55 + index * 0.05, 0.2 + index * 0.04, 0.24],
        [-0.6, 0.015, 0.3 + index * 0.02],
      ],
      0.005,
      0.06,
      { steps: 18, sides: 4 },
    );
}

export function table(kit: Kit, width: number): void {
  kit.box(0, 0.715, 0, width, 0.028, depth, 0.36, { edge: 0.85 });
  kit.box(0, 0.7, 0, width - 0.05, 0.015, 0.75, 0.16, { edge: 0 });
  for (const side of [-1, 1]) leg(kit, side * (width / 2 - 0.08));
  cableTray(kit, width);
}

export function divider(kit: Kit, width: number): void {
  kit.box(0, 0.74, 0.4, width, 0.34, 0.02, 0.13, { finish: 'cloth', edge: 0.5 });
  for (let index = 1; index < 6; index += 1) {
    const x = -width / 2 + (index * width) / 6;
    kit.line([x, 0.75, 0.389], [x, 1.07, 0.389], 0.12, true);
  }
}
