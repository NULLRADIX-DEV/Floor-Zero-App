import type { Room, RoomId } from './shapes';

export const floorSize = { width: 34, depth: 30 } as const;

export const rooms: readonly Room[] = [
  { id: 'ceo', title: 'CEO', left: 0, back: 0, right: 7, front: 7 },
  { id: 'plan', title: 'Planung', left: 7, back: 0, right: 14, front: 7 },
  { id: 'lead', title: 'Leitung', left: 14, back: 0, right: 22, front: 7 },
  { id: 'archive', title: 'Archiv', left: 22, back: 0, right: 28.5, front: 7 },
  { id: 'server', title: 'Server', left: 28.5, back: 0, right: 34, front: 7 },
  { id: 'dev', title: 'Entwicklung', left: 0, back: 9, right: 15, front: 22.4 },
  { id: 'quality', title: 'Qualität', left: 17, back: 9, right: 34, front: 13.4 },
  { id: 'media', title: 'Medien', left: 17, back: 13.4, right: 34, front: 17.9 },
  { id: 'business', title: 'Business', left: 17, back: 17.9, right: 34, front: 22.4 },
  { id: 'freelance', title: 'Freelancer', left: 0, back: 22.4, right: 11, front: 30 },
  { id: 'pause', title: 'Pause', left: 11, back: 22.4, right: 34, front: 30 },
];

export const roomOf = (id: RoomId): Room => rooms.find((room) => room.id === id)!;

// a team without a room of its own sits with the developers
export const roomOfTeam = (team: string): RoomId =>
  rooms.find((room) => room.title === team)?.id ?? 'dev';

export const roomAt = (x: number, z: number): Room | null =>
  rooms.find((r) => x >= r.left && x < r.right && z >= r.back && z < r.front) ?? null;
