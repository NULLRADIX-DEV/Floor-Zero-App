import type { Point } from './shapes';

export const distance = (a: Point, b: Point): number => Math.hypot(b.x - a.x, b.z - a.z);

export const mix = (a: Point, b: Point, part: number): Point => ({
  x: a.x + (b.x - a.x) * part,
  z: a.z + (b.z - a.z) * part,
});

// the metres walked up to each point of a line
export function travelled(line: readonly Point[]): number[] {
  const way = [0];
  for (let index = 1; index < line.length; index += 1)
    way.push(way[index - 1]! + distance(line[index - 1]!, line[index]!));
  return way;
}

// the same line in equal steps of at most that length
export function evenly(line: readonly Point[], step: number): Point[] {
  const way = travelled(line);
  const length = way.at(-1)!;
  const count = Math.max(1, Math.ceil(length / step));
  let from = 0;
  return Array.from({ length: count + 1 }, (_, index) => {
    const along = (index * length) / count;
    while (from < line.length - 2 && way[from + 1]! < along) from += 1;
    const span = way[from + 1]! - way[from]!;
    return mix(line[from]!, line[from + 1]!, span > 0 ? (along - way[from]!) / span : 0);
  });
}

// how far a way turns at b, without one of the neighbours there is no turn
export function bendAt(a: Point | undefined, b: Point, c: Point | undefined): number {
  if (!a || !c) return 0;
  const [ux, uz, wx, wz] = [b.x - a.x, b.z - a.z, c.x - b.x, c.z - b.z];
  return Math.abs(Math.atan2(ux * wz - uz * wx, ux * wx + uz * wz));
}
