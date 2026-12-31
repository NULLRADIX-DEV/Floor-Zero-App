import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

const notes = 17;
const columns = 4;
const tones = [0.12, 0.35, 0.55, 0.22];

// blank slips, one column after the other, none of them quite straight
export function pinNotes(kit: Kit, random: Random): void {
  for (let note = 0; note < notes; note += 1) {
    const column = note % columns;
    const x = -0.7 + column * 0.465 + between(random, -0.06, 0.06);
    const y = 1.68 - Math.floor(note / columns) * 0.19;
    const roll = between(random, -0.06, 0.06);
    kit.plane(x, y, 0.02, 0.13, 0.11, tones[column]!, { turn: [0, 0, roll] });
  }
}
