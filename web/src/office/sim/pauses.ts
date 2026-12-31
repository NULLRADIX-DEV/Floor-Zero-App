import { pace } from '../../motion/pace';
import type { Spot } from '../floor/shapes';
import { pauseSpots } from '../floor/spots';
import { randomOf } from '../random';

// every free person has an order of wishes that changes with their own slot
function wishesOf(id: string, now: number): Spot[] {
  const offset = randomOf(id)() * pace.pauseSlot;
  const random = randomOf(`${id}:${Math.floor((now / 1000 + offset) / pace.pauseSlot)}`);
  return pauseSpots
    .map((spot) => ({ spot, rank: random() }))
    .sort((a, b) => a.rank - b.rank)
    .map(({ spot }) => spot);
}

// a spot with a pair is only taken together with the next free person
// now: epoch milliseconds, people without a spot are not in the map
export function pausesAt(
  free: readonly string[],
  now: number,
  closed: ReadonlySet<string> = new Set(),
): ReadonlyMap<string, Spot> {
  const waiting = [...free].sort();
  const taken = new Map<string, Spot>();
  const used = new Set(closed);
  const give = (id: string, spot: Spot) => {
    taken.set(id, spot);
    used.add(spot.id);
  };

  for (let id = waiting.shift(); id !== undefined; id = waiting.shift()) {
    const spot = wishesOf(id, now).find(
      (one) =>
        !used.has(one.id) && (one.pair === null || (waiting.length > 0 && !used.has(one.pair))),
    );
    if (!spot) continue;
    give(id, spot);
    const partner = pauseSpots.find((other) => other.id === spot.pair);
    if (partner) give(waiting.shift()!, partner);
  }
  return taken;
}
