// chooses points so that none crowds another, the coarsest first: every zoom sees an even spread

// for every candidate the first distance it keeps, counted from one, 0 where it has no room
export function spreadEvenly(
  place: Float32Array,
  group: Uint8Array,
  distances: readonly number[],
): Uint8Array {
  const count = group.length;
  let buckets = 16;
  while (buckets < count) buckets *= 2;
  const mask = buckets - 1;
  const head = new Int32Array(buckets);
  const next = new Int32Array(count);
  const taken = new Uint8Array(count);
  let wide = 1; // cells are twice the distance, so a neighbour sits in one of eight

  const bucket = (x: number, y: number, z: number, of: number) =>
    (Math.imul(x, 73856093) ^ Math.imul(y, 19349663) ^ Math.imul(z, 83492791) ^ of) & mask;

  const keep = (one: number) => {
    const at = bucket(
      Math.floor(place[one * 3]! / wide),
      Math.floor(place[one * 3 + 1]! / wide),
      Math.floor(place[one * 3 + 2]! / wide),
      group[one]!,
    );
    next[one] = head[at]!;
    head[at] = one + 1;
  };

  const crowded = (one: number, nearest: number) => {
    const x = place[one * 3]!;
    const y = place[one * 3 + 1]!;
    const z = place[one * 3 + 2]!;
    const of = group[one]!;
    const cellX = Math.floor(x / wide - 0.5);
    const cellY = Math.floor(y / wide - 0.5);
    const cellZ = Math.floor(z / wide - 0.5);
    for (let corner = 0; corner < 8; corner += 1) {
      const at = bucket(
        cellX + (corner & 1),
        cellY + ((corner >> 1) & 1),
        cellZ + (corner >> 2),
        of,
      );
      for (let other = head[at]!; other; other = next[other - 1]!) {
        const from = (other - 1) * 3;
        const dx = place[from]! - x;
        const dy = place[from + 1]! - y;
        const dz = place[from + 2]! - z;
        if (dx * dx + dy * dy + dz * dz < nearest && group[other - 1] === of) return true;
      }
    }
    return false;
  };

  distances.forEach((distance, level) => {
    wide = distance * 2;
    head.fill(0);
    for (let one = 0; one < count; one += 1) if (taken[one]) keep(one);
    for (let one = 0; one < count; one += 1) {
      if (taken[one] || crowded(one, distance * distance)) continue;
      taken[one] = level + 1;
      keep(one);
    }
  });
  return taken;
}
