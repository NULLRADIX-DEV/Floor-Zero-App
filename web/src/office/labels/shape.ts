import type { Place } from '../office';

// bare: the name alone, slim: the work only where there is room, full: always with it
export type Shape = 'bare' | 'slim' | 'full';

export function shapeOf(place: Place, lookedAt: boolean, far: boolean): Shape {
  if (lookedAt) return 'full';
  if (far || place.level === 'overview' || place.level === 'floor') return 'bare';
  return place.level === 'room' ? 'slim' : 'full';
}
