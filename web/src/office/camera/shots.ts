import type { Room } from '../floor/shapes';
import type { Edges, Place, ViewId } from '../office';
import type { Figure } from '../sim/shapes';
import type { Lens } from '../views/view';

export interface Free {
  width: number;
  height: number;
  edges: Edges;
}

export interface At {
  room: Room | null;
  figure: Figure | null;
}

const degrees = Math.PI / 180;
export const spreads: Readonly<Record<ViewId, number>> = {
  solid: Math.tan(13 * degrees),
  dots: Math.tan(0.4 * degrees),
};
const wide = spreads.solid;
// the person view
const sight = { distance: 7.2, polar: 1.22 };

// wheel range and narrow windows, distances of the solid lens
export const nearest = 3;
export const furthest = 110;

const narrowWindow = 820;
// a window this low is a phone on its side
const lowWindow = 500;

// distances here are those of the solid lens, whatever the view
type Shot = Omit<Lens, 'spread'>;

const freeWidth = ({ width, edges }: Free) => width - edges.left - edges.right;
const freeHeight = ({ height, edges }: Free) => height - edges.top - edges.bottom;

export function shotOf(view: ViewId, place: Place, free: Free, at: At): Lens {
  const shot = (view === 'solid' ? solid : dots)(place, free, at);
  const distance = shot.distance * (wide / spreads[view]);
  return { ...shot, distance, spread: spreads[view] };
}

// whether the place leaves the camera turned as it is
export const keepsAzimuth = (view: ViewId, place: Place) =>
  view === 'solid' && place.level === 'walk';

const middleOf = ({ left, back, right, front }: Room) => ({
  x: (left + right) / 2,
  z: (back + front) / 2,
});

// how much further a covered or slim window has to stand
const roomy = (free: Free) =>
  Math.max(free.height / freeHeight(free), (1.5 * free.height) / freeWidth(free));

function solid(place: Place, free: Free, { room, figure }: At): Shot {
  if (place.level === 'room' && room) {
    const shot = { ...middleOf(room), y: 0.5, azimuth: 0.5, polar: 0.95 };
    const table = 7 + Math.max((room.right - room.left) * 1.3, (room.front - room.back) * 1.9);
    const distance = Math.max(
      (table * free.height) / freeHeight(free),
      containing(room, shot, free),
    );
    return { ...shot, distance };
  }
  if (place.level === 'person' && figure) {
    const { x, z, yaw, seated } = figure;
    return { x, y: 1.12 - 0.2 * seated, z, ...sight, azimuth: yaw - 0.5 };
  }
  if (place.level === 'walk' && figure)
    return { x: figure.x, y: 1.15, z: figure.z, distance: 11.5, azimuth: 0.62, polar: 1.1 };
  return { x: 17.4, y: 0, z: 16.6, distance: 80 * roomy(free), azimuth: 0.62, polar: 0.92 };
}

// the distance from which the whole floor of the room is inside the free part
function containing(room: Room, shot: Omit<Shot, 'distance'>, free: Free): number {
  const { azimuth, polar } = shot;
  const flat = Math.sin(polar);
  const lift = Math.cos(polar);
  const sin = Math.sin(azimuth);
  const cos = Math.cos(azimuth);
  const across = (wide * freeWidth(free)) / free.height;
  const upward = (wide * freeHeight(free)) / free.height;
  let distance = 0;

  for (const x of [room.left - shot.x, room.right - shot.x])
    for (const z of [room.back - shot.z, room.front - shot.z]) {
      const towards = x * sin * flat - shot.y * lift + z * cos * flat;
      const sideways = Math.abs(x * cos - z * sin);
      const upwards = Math.abs(-x * sin * lift - shot.y * flat - z * cos * lift);
      distance = Math.max(distance, towards + Math.max(sideways / across, upwards / upward));
    }
  return distance;
}

// the distance that shows width x height metres
function fit(width: number, height: number, free: Free): number {
  const byWidth = (freeWidth(free) - 70) / width;
  const narrow = free.width < narrowWindow || free.height < lowWindow;
  // a small window has no room to spare above and below
  const spare = narrow ? freeHeight(free) : Math.min(free.height - 170, freeHeight(free));
  const zoom = Math.min(byWidth, spare / height);
  const distance = free.height / (2 * wide * zoom);
  // however far that is: a small window shows the whole floor too
  return narrow ? Math.max(nearest, distance) : distance;
}

function dots(place: Place, free: Free, { room, figure }: At): Shot {
  if (place.level === 'room' && room) {
    const back = room.back ? 1.1 : 2.6;
    const width = room.right - room.left + 0.6;
    const height = (room.front - room.back) * 0.69 + back * 0.75;
    const distance = fit(width, height, free);
    return { ...middleOf(room), y: back * 0.4, distance, azimuth: 0, polar: 0.82 };
  }
  if (place.level === 'person' && figure) {
    const { x, z, seated } = figure;
    return { x, y: 1.12 - 0.2 * seated, z, distance: 6.4, azimuth: 0.42, polar: 1.02 };
  }
  if (place.level === 'walk' && figure)
    return { x: figure.x, y: 1.15, z: figure.z, distance: 17, azimuth: 0.42, polar: 0.88 };
  if (place.level === 'floor') {
    const distance = fit(34.6, 27, free);
    return { x: 17, y: 0, z: 14.4, distance, azimuth: 0, polar: 0.64 };
  }
  return { x: 17.6, y: 0, z: 17.6, distance: fit(46, 31, free), azimuth: 0.785, polar: 0.97 };
}
