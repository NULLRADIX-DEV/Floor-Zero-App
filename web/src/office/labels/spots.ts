import { focusRank, importantRank, waitRank, type LabelBox, type Spot } from './boxes';
import { clamp, type Rect } from './rects';

const highest = 5; // steps, the last way out of a waiting name

// best first
export function spotsOf({ rank, lift }: LabelBox): readonly Spot[] {
  const at = (level: number, ...sides: number[]) => sides.map((side) => ({ level, side }));
  if (!lift) return at(0, 0);
  if (rank < waitRank) return [...at(0, 0), ...at(1, 0)];
  return [
    ...at(0, 0),
    ...at(1, 0),
    ...at(0, -1, 1),
    ...at(1, -1, 1),
    ...at(2, 0, -1, 1),
    ...Array.from({ length: highest - 2 }, (_, index) => at(index + 3, 0, -1, 1)).flat(),
  ];
}

// how far it is moved into the picture, never down over its head unless focused
export function pushOf({ rank, x, y, width, height }: LabelBox, view: Rect) {
  const none = { x: 0, y: 0 };
  if (rank < importantRank) return none;
  const onScreen = x >= view.left && x <= view.right && y >= view.top && y <= view.bottom;
  if (rank < focusRank && !onScreen) return none;
  const across = clamp(x, view.left + width / 2, view.right - width / 2) - x;
  if (rank < focusRank) return { x: across, y: 0 };
  return { x: across, y: clamp(y, view.top + height, view.bottom) - y };
}
