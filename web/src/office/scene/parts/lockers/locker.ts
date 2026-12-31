import type { Kit } from '../../kit';

const doors = 4;
const doorHeight = 0.32;

export function locker(kit: Kit): void {
  kit.box(0, 0, 0, 0.5, 1.3, 0.5, 0.34, { finish: 'metal', edge: 0.75 });
  for (let door = 0; door < doors; door += 1) {
    const bottom = door * doorHeight;
    kit.line([-0.24, 0.02 + bottom, 0.252], [0.24, 0.02 + bottom, 0.252], 0.45);
    // handle and name plate
    kit.small(0, 0.24 + bottom, 0.26, 0.14, 0.02, 0.02, 0.85, { finish: 'metal' });
    kit.small(0, 0.28 + bottom, 0.254, 0.1, 0.035, 0.004, 0.9, { edge: 0 });
  }
}
