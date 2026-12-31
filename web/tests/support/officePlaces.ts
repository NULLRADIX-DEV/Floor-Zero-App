import { headHeight } from '../../src/office/camera/sight';
import { seats } from '../../src/office/floor/seats';
import { archiveSpots, behind, pauseSpots, planningSpots } from '../../src/office/floor/spots';
import type { Piece } from '../../src/office/floor/pieces';

// every place somebody can rest at
export const places = [
  ...[...pauseSpots, ...archiveSpots, ...planningSpots].map((spot) => ({
    ...spot,
    seated: spot.seat ? 1 : 0,
  })),
  ...seats.map(({ id, x, z, yaw }) => ({ id, x, z, yaw, seated: 1 })),
  ...seats
    .filter((seat) => !/planning|sofa/.test(seat.id))
    .map((seat) => ({ ...behind(seat), seated: 0 })),
];

export type Resting = (typeof places)[number];

export const headOf = ({ x, z, seated }: { x: number; z: number; seated: number }) => ({
  x,
  y: headHeight(seated),
  z,
});

// whoever sits has their own chair under them, not where the plan has it
export const without =
  ({ id }: { id: string }) =>
  (piece: Piece): boolean =>
    !(piece.kind === 'chair' && piece.id === id);
