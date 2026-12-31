import { Raycaster, Vector2, Vector3, type PerspectiveCamera } from 'three';
import type { Point } from '../floor/shapes';
import type { Lens } from '../views/view';
import { spreads } from './shots';

export interface ScreenPoint {
  x: number;
  y: number;
}

export interface Screen {
  width: number;
  height: number;
}

const ray = new Raycaster();

export function eyeOf({ x, y, z, distance, azimuth, polar }: Lens) {
  const flat = Math.sin(polar) * distance;
  return {
    x: x + Math.sin(azimuth) * flat,
    y: y + Math.cos(polar) * distance,
    z: z + Math.cos(azimuth) * flat,
  };
}

// shift: how far the picture is moved, to set its middle into the free part
export function aim(
  camera: PerspectiveCamera,
  lens: Lens,
  screen: Screen,
  shift: ScreenPoint,
): void {
  const { width, height } = screen;
  const eye = (lens.distance * lens.spread) / spreads.solid;
  camera.fov = (Math.atan(lens.spread) * 360) / Math.PI;
  camera.aspect = width / height;
  camera.near = Math.max(0.15, eye * 0.12, lens.distance - 75);
  camera.far = Math.max(260, lens.distance + 120);
  const from = eyeOf(lens);
  camera.position.set(from.x, from.y, from.z);
  camera.lookAt(lens.x, lens.y, lens.z);
  camera.setViewOffset(width, height, shift.x, shift.y, width, height);
  camera.updateMatrixWorld();
}

export function project(
  camera: PerspectiveCamera,
  screen: Screen,
  point: { x: number; y: number; z: number },
): { x: number; y: number; depth: number } {
  const at = new Vector3(point.x, point.y, point.z).project(camera);
  return {
    x: ((at.x + 1) * screen.width) / 2,
    y: ((1 - at.y) * screen.height) / 2,
    depth: at.z,
  };
}

// where the ray through a point of the screen meets the level at this height
export function hit(
  camera: PerspectiveCamera,
  screen: Screen,
  at: ScreenPoint,
  height: number,
): Point | null {
  const across = (at.x / screen.width) * 2 - 1;
  ray.setFromCamera(new Vector2(across, 1 - (at.y / screen.height) * 2), camera);
  const { origin, direction } = ray.ray;
  const along = (height - origin.y) / direction.y;
  if (!(along > 0)) return null;
  return { x: origin.x + direction.x * along, z: origin.z + direction.z * along };
}
