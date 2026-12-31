import type { Kit } from '../../kit';

export function drives(kit: Kit, y: number): void {
  for (let index = 0; index < 10; index += 1)
    kit.small(-0.2 + index * 0.036, y + 0.014, 0.415, 0.03, 0.056, 0.006, 0.22, { edge: 0.16 });
  for (let index = 0; index < 2; index += 1) kit.led(0.2 + index * 0.022, y + 0.045, 0.418);
}
