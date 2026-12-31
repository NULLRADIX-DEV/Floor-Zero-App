import type { Point } from './shapes';

// across is local x, along is local z of something that stands at origin
export function local(origin: Point & { yaw: number }, across: number, along: number): Point {
  const [cos, sin] = [Math.cos(origin.yaw), Math.sin(origin.yaw)];
  return { x: origin.x + across * cos + along * sin, z: origin.z - across * sin + along * cos };
}
