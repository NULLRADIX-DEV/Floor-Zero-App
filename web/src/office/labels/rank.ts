import type { Point } from '../floor/shapes';
import type { Place } from '../office';
import { ceoId } from '../state';
import { askedRank, focusRank, importantRank, waitRank } from './boxes';

export interface Standing {
  id: string;
  role: string;
  focused: boolean;
  chosen: boolean;
  hovered: boolean;
  speaking: boolean;
  hand: boolean;
  elsewhere: boolean; // in another room than the one shown
  unasked: boolean; // the place shown does not ask for this one
}

export function rankOfPerson(one: Standing): number {
  if (one.focused) return focusRank;
  if (one.elsewhere) return -1;
  if (one.chosen) return 8;
  // a waiting name that is pointed at must not give way
  if (one.hovered) return one.hand ? waitRank : askedRank;
  if (one.unasked) return -1;
  if (one.hand || one.id === ceoId) return waitRank;
  if (one.speaking) return importantRank;
  return one.role === 'cto' ? 2 : 1;
}

const inReach = 7; // metres around the walking CEO

export const isFar = (place: Place, at: Point, ceo: Point | null): boolean =>
  place.level === 'walk' && !!ceo && Math.hypot(at.x - ceo.x, at.z - ceo.z) >= inReach;

// a chosen person leaves room for whoever calls, a walk for whoever is near or waits
export function isUnasked(
  place: Place,
  { speaking, hand }: Pick<Standing, 'speaking' | 'hand'>,
  at: Point,
  ceo: Point | null,
): boolean {
  if (place.level === 'person') return !speaking && !hand;
  return !hand && isFar(place, at, ceo);
}

// rooms are named from above only
export function rankOfRoom(focused: boolean, fromAbove: boolean): number {
  if (focused) return focusRank;
  return fromAbove ? 4 : -1;
}
