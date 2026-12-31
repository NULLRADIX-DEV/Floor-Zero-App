import { PerspectiveCamera, Vector3 } from 'three';
import type { Free } from '../../src/office/camera/shots';
import type { Room } from '../../src/office/floor/shapes';
import type { Lens } from '../../src/office/views/view';

export const windows = [
  [2560, 1440],
  [1440, 900],
  [820, 1180],
  [390, 844],
] as const;

export const freeOf = (width: number, height: number, over: Partial<Free['edges']> = {}): Free => ({
  width,
  height,
  edges: { top: 0, right: 0, bottom: 0, left: 0, ...over },
});

export const cornersOf = (room: Room) =>
  [room.left, room.right].flatMap((x) => [room.back, room.front].map((z) => ({ x, z })));

// seen by a lens whose middle is the middle of the free part, in pixels from that middle
export function seenBy(lens: Lens, free: Free) {
  const camera = new PerspectiveCamera(
    (Math.atan(lens.spread) * 360) / Math.PI,
    free.width / free.height,
    0.15,
    lens.distance + 500,
  );
  const flat = Math.sin(lens.polar) * lens.distance;
  camera.position.set(
    lens.x + Math.sin(lens.azimuth) * flat,
    lens.y + Math.cos(lens.polar) * lens.distance,
    lens.z + Math.cos(lens.azimuth) * flat,
  );
  camera.lookAt(lens.x, lens.y, lens.z);
  camera.updateMatrixWorld();
  return (x: number, z: number) => {
    const at = new Vector3(x, 0, z).project(camera);
    return { x: (at.x * free.width) / 2, y: (-at.y * free.height) / 2 };
  };
}
