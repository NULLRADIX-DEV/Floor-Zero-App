import { cellClearance, cellCount, columns, exitsFrom, margin, moves, occupiedCells } from './grid';

// a metre close to furniture counts like several metres of free floor
const freeFrom = 0.65;
const crowded = 7;
const sideCost = 10;
const diagonalCost = 14;

const dearness = Float32Array.from({ length: cellCount }, (_, cell) => {
  const tightness = Math.max(0, freeFrom - cellClearance(cell)) / (freeFrom - margin);
  return 1 + crowded * Math.min(1, tightness) ** 2;
});
// plain tables, the loop below runs for thousands of cells
const offset = Int32Array.from(moves);
const exits = Uint8Array.from(dearness, (_, cell) => exitsFrom(cell));
const price = Int32Array.from({ length: cellCount * offset.length }, (_, at) =>
  Math.round(dearness[at >> 3]! * ((at & 7) < 4 ? sideCost : diagonalCost)),
);
const column = Int16Array.from(dearness, (_, cell) => cell % columns);
const line = Int16Array.from(dearness, (_, cell) => Math.floor(cell / columns));

// a ring of buckets, wide enough for the dearest step and what the guess can add
const buckets = 256;
const head = new Int32Array(buckets);
const below = new Int32Array(cellCount * moves.length);
const entry = new Int32Array(cellCount * moves.length);

const cost = new Int32Array(cellCount);
const parent = new Int32Array(cellCount);
const seen = new Int32Array(cellCount);
const done = new Int32Array(cellCount);
let call = 0;

// the cheapest way over the cells from one open cell to another
export function search(first: number, last: number): number[] | null {
  const lastColumn = column[last]!;
  const lastLine = line[last]!;
  const guess = (cell: number) => {
    const across = Math.abs(column[cell]! - lastColumn);
    const along = Math.abs(line[cell]! - lastLine);
    const long = across > along ? across : along;
    const short = across + along - long;
    return sideCost * long + (diagonalCost - sideCost) * short;
  };
  call += 1;
  // where somebody stands counts as done
  for (const cell of occupiedCells) done[cell] = call;
  head.fill(0);
  let key = guess(first);
  let entries = 1;
  let waiting = 1;
  entry[1] = first;
  below[1] = 0;
  head[key & (buckets - 1)] = 1;
  cost[first] = 0;
  seen[first] = call;
  while (waiting > 0) {
    while (head[key & (buckets - 1)] === 0) key += 1;
    const top = head[key & (buckets - 1)]!;
    head[key & (buckets - 1)] = below[top]!;
    waiting -= 1;
    const cell = entry[top]!;
    if (cell === last) {
      const path = [cell];
      while (path.at(-1) !== first) path.push(parent[path.at(-1)!]!);
      return path.reverse();
    }
    if (done[cell] === call) continue;
    done[cell] = call;
    const open = exits[cell]!;
    for (let index = 0; index < 8; index += 1) {
      if (!(open & (1 << index))) continue;
      const next = cell + offset[index]!;
      const total = cost[cell]! + price[(next << 3) | index]!;
      if (done[next] === call || (seen[next] === call && cost[next]! <= total)) continue;
      seen[next] = call;
      cost[next] = total;
      parent[next] = cell;
      const estimate = total + guess(next);
      const bucket = (estimate > key ? estimate : key) & (buckets - 1);
      entries += 1;
      waiting += 1;
      entry[entries] = next;
      below[entries] = head[bucket]!;
      head[bucket] = entries;
    }
  }
  return null;
}
