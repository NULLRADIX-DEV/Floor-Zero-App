import { roomAt } from '../floor/rooms';
import type { Place, ViewId } from '../office';
import type { OfficeCamera } from './camera';
import type { ScreenPoint } from './projection';

// where a view shows the whole office
export const homeOf = (view: ViewId): Place => ({ level: view === 'dots' ? 'floor' : 'overview' });

// zooms, and in the dotted view steps between overview, floor and room
export function zoomBy(
  camera: OfficeCamera,
  factor: number,
  at: ScreenPoint | null,
  moved: (place: Place) => void,
): void {
  camera.zoom(factor, at);
  stepLevel(camera, factor < 1, at, moved);
}

export function stepLevel(
  camera: OfficeCamera,
  inward: boolean,
  at: ScreenPoint | null,
  moved: (place: Place) => void,
): boolean {
  const next = camera.shown === 'dots' ? stepFrom(camera, inward, at) : null;
  if (!next) return false;
  camera.go(next);
  moved(next);
  return true;
}

// the gap between going in and out keeps the places from flickering
function stepFrom(camera: OfficeCamera, inward: boolean, at: ScreenPoint | null): Place | null {
  const { distance, place } = camera;
  const floor = camera.reach({ level: 'floor' });

  if (place.level === 'overview') {
    const close = distance < 0.8 * camera.reach({ level: 'overview' });
    return inward && close ? { level: 'floor' } : null;
  }
  if (place.level === 'room') {
    const out = distance > Math.max(0.7 * floor, 1.15 * camera.reach(place));
    return !inward && out ? { level: 'floor' } : null;
  }
  if (place.level !== 'floor') return null;
  if (!inward) return distance > 1.3 * floor ? { level: 'overview' } : null;
  if (distance >= 0.6 * floor) return null;
  const under = at ?? camera.middle;
  const point = camera.floorAt(under.x, under.y);
  const room = point && roomAt(point.x, point.z);
  return room ? { level: 'room', room: room.id } : null;
}
