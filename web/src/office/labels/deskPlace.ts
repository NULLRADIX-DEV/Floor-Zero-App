import { pieces } from '../floor/pieces';
import { roomAt, roomOfTeam } from '../floor/rooms';
import type { RoomId } from '../floor/shapes';

const desks = pieces.filter((piece) => piece.kind === 'desk');

export interface DeskPlace {
  order: number; // by room and desk
  room: RoomId;
}

export function deskPlace(role: string, team: string): DeskPlace {
  const order = desks.findIndex((desk) => desk.id === role);
  const desk = desks[order];
  if (!desk) return { order: desks.length, room: roomOfTeam(team) };
  return { order, room: roomAt(desk.x, desk.z)!.id };
}
