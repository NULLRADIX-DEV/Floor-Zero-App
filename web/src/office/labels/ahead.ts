import { clamp, joined, overlaps, widened, type Rect } from './rects';

export interface Drift {
  x: number;
  y: number;
}

// what a label already takes of the picture, drift in pixels per second
export interface Taken {
  id: string;
  rect: Rect;
  drift?: Drift;
}

export const gap = { x: 3, y: 2 };
// pixels, a camera that jumps says nothing about what comes
export const furthest = 150;

// whether the two touch within the seconds if both go on as they do
export function meets(rect: Rect, drift: Drift | undefined, other: Taken, seconds: number) {
  const way = (axis: keyof Drift) =>
    clamp(((drift?.[axis] ?? 0) - (other.drift?.[axis] ?? 0)) * seconds, -furthest, furthest);
  const x = way('x');
  const y = way('y');
  const swept = {
    left: rect.left + Math.min(x, 0),
    top: rect.top + Math.min(y, 0),
    right: rect.right + Math.max(x, 0),
    bottom: rect.bottom + Math.max(y, 0),
  };
  return overlaps(swept, widened(other.rect, gap.x, gap.y));
}

export const meetsAny = (
  rect: Rect,
  drift: Drift | undefined,
  taken: readonly Taken[],
  seconds: number,
) => taken.some((other) => meets(rect, drift, other, seconds));

const middle = ({ top, bottom }: Rect) => top + bottom;

// a glide crosses nobody, whoever is about to be in the way may only be left behind
export function glides(
  from: Rect,
  to: Rect,
  drift: Drift | undefined,
  taken: readonly Taken[],
  seconds: number,
): boolean {
  const passed = joined(from, to);
  const upwards = to.bottom <= from.bottom;
  return taken.every((other) => {
    if (!meets(passed, drift, other, seconds)) return true;
    const below = middle(other.rect) >= middle(from);
    return !overlaps(from, other.rect) && meets(from, drift, other, seconds) && below === upwards;
  });
}
