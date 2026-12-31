import type { Gap } from '../../floor/pieces';
import type { PieceBuilder } from '../kit';
import { door } from '../parts/wall/door';
import { segment } from '../parts/wall/segment';

const shortest = 0.05;

// what is left of the wall between its gaps
function solid(length: number, gaps: readonly Gap[]): Gap[] {
  const parts: Gap[] = [];
  let from = 0;
  for (const [start, end] of [...gaps, [length, length] as const]) {
    if (start - from > shortest) parts.push([from, start]);
    from = end;
  }
  return parts;
}

const wall: PieceBuilder<'wall'> = (kit, { length, gaps, low }) => {
  for (const [from, to] of solid(length, gaps)) segment(kit, from, to, low);
  if (!low) for (const [from, to] of gaps) door(kit, from, to);
};

export default wall;
