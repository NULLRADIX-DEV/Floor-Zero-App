export { distanceTo } from '../../src/office/floor/footprints';
import type { Footprint } from '../../src/office/floor/footprints';

type Corner = readonly [number, number];

function corners({ x, z, width, depth, yaw }: Footprint): Corner[] {
  const [c, s] = [Math.cos(yaw), Math.sin(yaw)];
  return [
    [-1, -1],
    [1, -1],
    [1, 1],
    [-1, 1],
  ].map(([a, b]) => {
    const [u, v] = [(a! * width) / 2, (b! * depth) / 2];
    return [x + u * c + v * s, z - u * s + v * c];
  });
}

export function overlap(first: Footprint, second: Footprint): boolean {
  const shapes = [corners(first), corners(second)] as const;
  return [first.yaw, second.yaw]
    .flatMap((yaw) => [yaw, yaw + Math.PI / 2])
    .every((axis) => {
      const [a, b] = shapes.map((shape) => {
        const along = shape.map(([x, z]) => x * Math.cos(axis) - z * Math.sin(axis));
        return [Math.min(...along), Math.max(...along)] as const;
      }) as [readonly [number, number], readonly [number, number]];
      return Math.min(a[1], b[1]) - Math.max(a[0], b[0]) > 0.01;
    });
}
