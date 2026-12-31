import { roomOf } from '../floor/rooms';
import type { RoomId } from '../floor/shapes';
import type { Light } from './kit';

const ceiling = (x: number, z: number, radius: number, strength: number, room: RoomId): Light => ({
  x,
  z,
  radius,
  strength,
  channel: 'ceiling',
  clip: roomOf(room),
});

// painted light that belongs to no piece
export const roomLights: readonly Light[] = [
  ceiling(0.8, 4.6, 1.8, 0.4, 'ceo'),
  ceiling(5, 26, 5, 0.3, 'freelance'),
  ceiling(27.6, 27.6, 3.6, 0.68, 'pause'),
];
