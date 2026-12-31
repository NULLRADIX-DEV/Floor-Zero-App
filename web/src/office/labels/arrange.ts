import { meets, meetsAny, type Taken } from './ahead';
import {
  focusRank,
  importantRank,
  rectOf,
  shiftOf,
  waitRank,
  type Head,
  type LabelBox,
  type Spot,
} from './boxes';
import { speak, tell, type Bubble, type Stood } from './extras';
import { atOnce, place, type Ground, type Last, type Now } from './place';
import { joined, type Rect } from './rects';
import { pushOf } from './spots';

export interface Placed extends Spot {
  id: string;
  push: { x: number; y: number }; // into the picture, the spot comes on top
  shown: boolean;
  told: boolean;
  bubble?: Bubble;
  waits: boolean; // does not move yet, somebody is still leaving its way
}

export function arrange(
  boxes: readonly LabelBox[],
  heads: readonly Head[],
  view: Rect,
  last: ReadonlyMap<string, Last>,
  now: Now = atOnce,
): readonly Placed[] {
  const seen = boxes.flatMap((box) =>
    box.from === undefined ? [] : [{ id: box.id, rect: rectOf(box, box.from), drift: box.drift }],
  );
  const standing = seen.filter(({ id }) => last.get(id)?.shown);
  const ground: Ground = { heads, view, now, standing };
  const stands = ({ id }: LabelBox) => Number(last.get(id)?.shown ?? false);
  const first = ({ rank }: LabelBox) => (rank >= waitRank ? rank : 0);
  const important = (box: LabelBox) => Number(box.rank >= importantRank);
  // who stands comes before a newcomer of the same weight
  const order = [...boxes].sort(
    (a, b) =>
      first(b) - first(a) ||
      important(b) - important(a) ||
      stands(b) - stands(a) ||
      b.rank - a.rank,
  );

  // while the camera moves a told box is placed as large as it is
  const sized = (box: LabelBox): LabelBox =>
    !now.calm && box.more && last.get(box.id)?.told ? { ...box, ...box.more } : box;

  const taken: Taken[] = [];
  const stood: Stood[] = [];
  const bubbles = new Map<string, Bubble>();
  const stand = (box: LabelBox) => {
    if (box.rank < 0) return;
    const one = sized(box);
    const spot = place(one, taken, ground, last.get(box.id));
    if (!spot) return;
    const push = pushOf(one, view);
    const to = rectOf(one, shiftOf(one, spot), push);
    const rect = one.from ? joined(to, rectOf(one, one.from)) : to;
    taken.push({ id: box.id, rect, drift: box.drift });
    stood.push({ box: one, spot });
  };
  for (const box of order.filter(important)) stand(box);
  for (const one of [...stood]) {
    const bubble = speak(one, taken, ground, last.get(one.box.id));
    if (bubble) bubbles.set(one.box.id, bubble);
  }
  for (const box of order.filter((box) => !important(box))) stand(box);

  // one that comes or moves waits until the others are gone from there
  const staying = new Set(stood.map(({ box }) => box.id));
  const leaving = seen.filter(({ id }) => !staying.has(id));
  const told = tell(stood, [...taken, ...leaving], ground, last);

  const comesTooSoon = ({ box, spot }: Stood) =>
    box.from === undefined &&
    box.rank < focusRank &&
    meetsAny(rectOf(box, shiftOf(box, spot), pushOf(box, view)), box.drift, seen, now.stay);
  const movesTooSoon = ({ box, spot }: Stood) => {
    if (box.from === undefined || box.rank >= focusRank) return false;
    const push = pushOf(box, view);
    const from = rectOf(box, box.from);
    const way = joined(from, rectOf(box, shiftOf(box, spot), push));
    return leaving.some(
      (other) => meets(way, box.drift, other, now.stay) && !meets(from, box.drift, other, now.stay),
    );
  };
  const placed = new Map<string, Placed>(
    stood.map((one) => {
      const { id } = one.box;
      const shown = !comesTooSoon(one);
      return [
        id,
        {
          id,
          ...one.spot,
          push: pushOf(one.box, view),
          shown,
          told: shown && told.has(id),
          bubble: shown ? bubbles.get(id) : undefined,
          waits: movesTooSoon(one),
        },
      ];
    }),
  );
  return boxes.map(({ id }) => {
    const was = last.get(id);
    return (
      placed.get(id) ?? {
        id,
        level: was?.level ?? 0,
        side: was?.side ?? 0,
        push: { x: 0, y: 0 },
        shown: false,
        told: false,
        waits: false,
      }
    );
  });
}
