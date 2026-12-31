import { open } from './grid';
import { local } from './local';
import { pieces } from './pieces';
import { roomAt } from './rooms';
import type { Point, Seat } from './shapes';

const behindDesk = 0.63;
const sofaSeats = [27, 28.2].map((x) => ({ x, z: 28.95, yaw: Math.PI }));

function seat(
  id: string,
  at: Point & { yaw: number },
  steps: readonly (readonly [across: number, along: number])[],
  chair = true,
  height = 0,
): Seat {
  const entries = steps
    .map(([across, along]) => local(at, across, along))
    .filter((entry) => open(entry.x, entry.z));
  return { id, ...at, height, room: roomAt(at.x, at.z)!.id, entries, chair };
}

const besideAChair = [
  [0.6, -0.35],
  [-0.6, -0.35],
  [0, -0.9],
] as const;

const deskSeats = pieces
  .filter((piece) => piece.kind === 'desk')
  .map(({ id, x, z, yaw }) =>
    seat(id, { ...local({ x, z, yaw }, 0, -behindDesk), yaw }, besideAChair),
  );

const planningSeats = pieces
  .filter((piece) => piece.kind === 'chair' && piece.id.startsWith('planning-'))
  .map((piece) => {
    const { id, x, z, yaw } = piece as Extract<typeof piece, { kind: 'chair' }>;
    return seat(id, { ...local({ x, z, yaw }, 0, 0.03), yaw }, besideAChair);
  });

const sofaPlaces = sofaSeats.map((at, index) =>
  seat(`sofa-${index + 1}`, at, [[0, 0.7]], false, -0.02),
);

export const seats: readonly Seat[] = [...deskSeats, ...planningSeats, ...sofaPlaces];

export function seatOf(role: string, room: string, taken: ReadonlySet<string>): Seat | null {
  const free = deskSeats.filter((desk) => !taken.has(desk.id));
  const own = free.find((desk) => desk.id === role);
  if (own) return own;
  // the desk of the CEO is nobody else's
  const spare = free.filter((desk) => desk.id !== 'ceo');
  return spare.find((desk) => desk.room === room) ?? spare[0] ?? null;
}
