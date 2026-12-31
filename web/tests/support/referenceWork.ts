// Work of the same kind as thirty ways, but none of the product: floods over a grid and lines of points
const columns = 136;
const cells = columns * 100;
const neighbours = [1, -1, columns, -columns];
const seen = new Uint8Array(cells);
const queue = new Int32Array(cells);

function flood(start: number, most: number): number {
  seen.fill(0);
  seen[start] = 1;
  queue[0] = start;
  let end = 1;
  for (let at = 0; at < end && end < most; at += 1)
    for (const offset of neighbours) {
      const next = queue[at]! + offset;
      if (next < 0 || next >= cells || seen[next]) continue;
      seen[next] = 1;
      queue[end] = next;
      end += 1;
    }
  return end;
}

function line(count: number): number {
  const points = Array.from({ length: count }, (_, index) => ({
    x: index * 0.1,
    z: Math.sin(index * 0.1),
  }));
  return points.slice(1).reduce((sum, point, index) => {
    const [dx, dz] = [point.x - points[index]!.x, point.z - points[index]!.z];
    return sum + Math.hypot(dx, dz) + Math.atan2(dx, dz);
  }, 0);
}

export function referenceWork(): number {
  let sum = 0;
  for (let way = 0; way < 90; way += 1) sum += flood((way * 451) % cells, 2500) + line(600);
  return sum;
}
