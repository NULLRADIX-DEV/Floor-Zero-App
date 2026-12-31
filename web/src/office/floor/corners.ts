import { cornerRoom } from './arcs';
import { clearance, open } from './grid';
import { bendAt, distance, mix } from './points';
import type { Point } from './shapes';

const sample = 0.2;
// the room to furniture a shortcut tries to keep
const shortcutRoom = 0.45;
// within this of its two ends a way goes wherever the floor is open
const nearEnd = 0.7;
// two corners closer than this leave no space to round them
const shortest = 0.8;
// lengths tried for a piece that is too short to turn at its ends
const lengthened = [1.6, 1.2, 0.8];

// can somebody go straight from a to b with that much room
function sees(a: Point, b: Point, room: number, ends: readonly Point[]): boolean {
  const steps = Math.ceil(distance(a, b) / sample);
  for (let step = 1; step < steps; step += 1) {
    const point = mix(a, b, step / steps);
    if (!open(point.x, point.z)) return false;
    if (clearance(point.x, point.z) < room && ends.every((end) => distance(point, end) > nearEnd))
      return false;
  }
  return true;
}

// the fewest corners that keep the room the replaced points had
function shortcuts(points: readonly Point[]): Point[] {
  const ends = [points[0]!, points.at(-1)!];
  const rooms = points.map((point) =>
    ends.some((end) => distance(point, end) <= nearEnd)
      ? shortcutRoom
      : Math.min(shortcutRoom, clearance(point.x, point.z)),
  );
  const reaches = (from: number, to: number) => {
    let room = shortcutRoom;
    for (let index = from; index <= to; index += 1) room = Math.min(room, rooms[index]!);
    return sees(points[from]!, points[to]!, room - 0.02, ends);
  };
  const corners = [points[0]!];
  for (let from = 0; from < points.length - 1;) {
    let [good, bad] = [from + 1, points.length];
    if (reaches(from, points.length - 1)) good = points.length - 1;
    else {
      for (let jump = 2; from + jump < bad; jump *= 2) {
        if (reaches(from, from + jump)) good = from + jump;
        else bad = from + jump;
      }
      while (bad - good > 1) {
        const middle = (good + bad) >> 1;
        if (reaches(from, middle)) good = middle;
        else bad = middle;
      }
    }
    corners.push(points[good]!);
    from = good;
  }
  return corners;
}

function merged(corners: Point[]): Point[] {
  const ends = [corners[0]!, corners.at(-1)!];
  for (let index = 1; index < corners.length - 1; index += 1) {
    const [a, b, c] = [corners[index - 1]!, corners[index]!, corners[index + 1]!];
    if (Math.min(distance(a, b), distance(b, c)) < shortest && sees(a, c, cornerRoom, ends)) {
      corners.splice(index, 1);
      index = Math.max(0, index - 2);
    }
  }
  return corners;
}

// would a turn get worse with that corner moved
function sharper(corners: readonly Point[], moving: number, to: Point): boolean {
  const moved = corners.map((corner, index) => (index === moving ? to : corner));
  return [moving - 1, moving, moving + 1].some(
    (at) =>
      corners[at] !== undefined &&
      bendAt(moved[at - 1], moved[at]!, moved[at + 1]) >
        bendAt(corners[at - 1], corners[at]!, corners[at + 1]) + 0.4,
  );
}

// walks a little further before turning, where two corners could not be merged
function widened(corners: Point[]): Point[] {
  const ends = [corners[0]!, corners.at(-1)!];
  const clear = (a: Point, b: Point) => sees(a, b, cornerRoom, ends);
  for (let index = 0; index < corners.length - 1; index += 1) {
    const length = distance(corners[index]!, corners[index + 1]!);
    if (length >= shortest) continue;
    for (const [moving, still] of [
      [index + 1, index],
      [index, index + 1],
    ] as const) {
      const [before, after] = [corners[moving - 1], corners[moving + 1]];
      if (!before || !after) continue;
      const further = lengthened
        .map((wanted) => mix(corners[still]!, corners[moving]!, wanted / length))
        .find(
          (point) =>
            clear(before, point) && clear(point, after) && !sharper(corners, moving, point),
        );
      if (further) {
        corners[moving] = further;
        break;
      }
    }
  }
  return corners;
}

// the corners of the way over the floor through the given points
export const cornersOf = (points: readonly Point[]): Point[] => widened(merged(shortcuts(points)));
