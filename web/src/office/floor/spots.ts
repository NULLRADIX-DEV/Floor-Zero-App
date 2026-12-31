import type { PoseId } from '../figure/poseId';
import { open } from './grid';
import { local } from './local';
import { seats } from './seats';
import type { Seat, Spot } from './shapes';

const back = Math.PI;
const right = Math.PI / 2;

const standing = (
  id: string,
  x: number,
  z: number,
  yaw: number,
  pose: PoseId,
  label: string,
  pair: string | null = null,
): Spot => ({ id, x, z, yaw, pose, seat: null, label, pair });

function sitting(seatId: string, pose: PoseId, label: string): Spot {
  const seat = seats.find((one) => one.id === seatId)!;
  return { id: seat.id, x: seat.x, z: seat.z, yaw: seat.yaw, pose, seat, label, pair: null };
}

export const pauseSpots: readonly Spot[] = [
  standing('table-tennis-1', 18.05, 27.1, right, 'pingPong', 'Tischtennis', 'table-tennis-2'),
  standing('table-tennis-2', 21.75, 27.1, -right, 'pingPong', 'Tischtennis', 'table-tennis-1'),
  standing('coffee', 15.45, 23.7, back, 'reach', 'Holt Kaffee'),
  standing('tea', 14.1, 23.7, back, 'reach', 'Kocht Tee'),
  sitting('sofa-1', 'sofa', 'Auf dem Sofa'),
  sitting('sofa-2', 'sofa', 'Auf dem Sofa'),
  standing('arcade', 32.5, 24.2, right, 'play', 'Am Spielautomaten'),
  standing('punching-bag', 23.4, 24.75, back, 'box', 'Am Boxsack'),
  standing('stretch', 25.9, 24.6, 0.3, 'stretch', 'Dehnt sich'),
  standing('bar-1', 13.1, 26.7, 2.6, 'hold', 'An der Bar', 'bar-2'),
  standing('bar-2', 17.2, 26.6, -2.6, 'hold', 'An der Bar', 'bar-1'),
];

const archive = (n: number, x: number, z: number, yaw: number): Spot =>
  standing(`archive-shelf-${n}`, x, z, yaw, 'search', 'Sucht im Archiv');

export const archiveSpots: readonly Spot[] = [
  archive(1, 23.3, 1.1, back),
  archive(2, 25.1, 1.1, back),
  archive(3, 27.2, 1.1, back),
  archive(4, 27.5, 3, right),
];

export const planningSpots: readonly Spot[] = [
  standing('plan-board', 9.7, 1.1, back, 'draw', 'Am Planungsboard'),
  ...[1, 2, 3, 4, 5, 6].map((n) =>
    sitting(`planning-${n}`, n % 2 ? 'rest' : 'think', 'In der Planung'),
  ),
];

export function behind(seat: Seat): Spot {
  const beside = local(seat, 0.35, -0.75);
  const at = open(beside.x, beside.z) ? beside : local(seat, -0.35, -0.75);
  const screen = local(seat, 0, 0.83);
  const yaw = Math.atan2(screen.x - at.x, screen.z - at.z);
  return standing(`behind-${seat.id}`, at.x, at.z, yaw, 'watch', 'Schaut über die Schulter');
}
