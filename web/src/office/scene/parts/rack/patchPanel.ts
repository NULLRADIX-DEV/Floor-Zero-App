import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

const ports = 12;
const cables = 5;
const portX = (index: number) => -0.21 + index * 0.03;

function sockets(kit: Kit, random: Random, y: number): void {
  for (let index = 0; index < ports; index += 1) {
    kit.small(portX(index), y + 0.03, 0.414, 0.021, 0.022, 0.004, 0.02, { edge: 0.14 });
    if (random() > 0.35) kit.led(portX(index), y + 0.062, 0.417);
  }
}

// hangs out in front and goes back into a socket nearby
function cable(kit: Kit, random: Random, y: number): void {
  const from = portX(Math.floor(random() * ports));
  const to = from + between(random, -0.1, 0.1);
  const loop = [
    [from, y + 0.04, 0.42],
    [from, y - 0.02, 0.47],
    [to, y - 0.09, 0.465],
    [to, y - 0.14, 0.42],
  ] as const;
  kit.tube(loop, 0.0045, between(random, 0.25, 0.8), { steps: 10, sides: 4 });
}

export function patchPanel(kit: Kit, random: Random, y: number): void {
  sockets(kit, random, y);
  for (let index = 0; index < cables; index += 1) cable(kit, random, y);
}
