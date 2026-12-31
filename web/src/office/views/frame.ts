import type { OfficeCamera } from '../camera/camera';
import { roomAt, roomOf } from '../floor/rooms';
import type { Room, RoomId } from '../floor/shapes';
import type { Place } from '../office';
import type { Company } from '../sim/shapes';
import type { Frame } from './view';

export interface Moment {
  seconds: number;
  motion: boolean;
  width: number;
  height: number;
  ratio: number;
  pointer: Frame['pointer'];
  hovered: string | null;
}

// the room the look is on, the others go dark
function roomFor(place: Place, company: Company): Room | null {
  if (place.level === 'room') return roomOf(place.room as RoomId);
  if (place.level !== 'person') return null;
  const figure = company.figure(place.person);
  return figure && roomAt(figure.x, figure.z);
}

export function frameOf(
  company: Company & { readonly time: number },
  camera: OfficeCamera,
  moment: Moment,
): Frame {
  const { lens, place } = camera;
  return {
    ...moment,
    company,
    lens,
    time: company.time,
    zoom: moment.height / (2 * lens.spread * lens.distance),
    room: roomFor(place, company),
  };
}
