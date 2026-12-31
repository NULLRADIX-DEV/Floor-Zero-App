import type { Drift } from './ahead';
import { standing, type Rect, type Size } from './rects';

export interface LabelBox extends Size {
  id: string;
  rank: number; // below 0 is never named
  x: number; // middle
  y: number; // lower edge at rest
  lift: number; // one step up to make room
  avoids: boolean; // heads, a room name minds only names
  more?: Size; // the box with the work, taken only where there is room
  speech?: Size; // the bubble over it
  drift?: Drift; // how its anchor moves
  from?: { side: number; up: number }; // where it is seen, from its anchor
}

// only its owner's label may lie on it, a kept one not even a waiting one's
export interface Head extends Rect {
  owner: string;
  kept?: boolean;
}

export interface Spot {
  level: number; // lifts above the head
  side: number; // -1 left of it, 1 right of it
}

export const focusRank = 9;
export const waitRank = 7; // the CEO and whoever waits, always readable
export const askedRank = 6; // looked at, comes at once
export const importantRank = 5; // pushed into the picture

export interface Shift {
  side: number; // by the spot
  up: number;
}

export const shiftOf = (box: LabelBox, { level, side }: Spot): Shift => ({
  side: side * (box.width / 2 + 4),
  up: level * box.lift,
});

export const rectOf = (box: LabelBox, { side, up }: Shift, push = { x: 0, y: 0 }): Rect =>
  standing(box.x + push.x + side, box.y + push.y - up, box);
