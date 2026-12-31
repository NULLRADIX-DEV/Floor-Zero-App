import { meetsAny, type Taken } from './ahead';
import { rectOf, shiftOf, type LabelBox, type Spot } from './boxes';
import { onKeptHead, type Ground, type Last } from './place';
import { clamp, inside, joined, overlaps, standing, widened } from './rects';
import { pushOf } from './spots';

export interface Stood {
  box: LabelBox;
  spot: Spot;
}

export interface Bubble {
  x: number; // from the middle of the name
  raise: number;
}

const bubbleGap = 10;
const spare = 6;

const cardOf = ({ box, spot }: Stood, { view }: Ground) =>
  rectOf(box, shiftOf(box, spot), pushOf(box, view));

// the bubble over a name, it never moves a name
export function speak(
  one: Stood,
  taken: Taken[],
  ground: Ground,
  was: Last | undefined,
): Bubble | undefined {
  const { box } = one;
  const { view, heads, now } = ground;
  if (!box.speech || (was && !was.spoken && was.spokenFor < now.hold)) return undefined;
  const card = cardOf(one, ground);
  const middle = (card.left + card.right) / 2;
  const half = box.speech.width / 2;
  const x = clamp(middle, view.left + half, view.right - half);
  const seconds = was?.spoken ? now.stay : now.come;
  for (const raise of [0, box.speech.height + 4]) {
    const rect = standing(x, card.top - bubbleGap - raise, box.speech);
    if (!inside(rect, view) || onKeptHead(rect, box.id, heads)) continue;
    if (meetsAny(rect, box.drift, taken, seconds)) continue;
    // the bubble comes along while its name glides
    const seen = box.from && rectOf(box, box.from);
    const way = seen
      ? joined(rect, {
          ...rect,
          top: rect.top + seen.top - card.top,
          bottom: rect.bottom + seen.top - card.top,
        })
      : rect;
    taken.push({ id: box.id, rect: way, drift: box.drift });
    return { x: x - middle, raise };
  }
  return undefined;
}

// which of the standing names have room for their work, the taken rects grow with them
export function tell(
  stood: readonly Stood[],
  taken: Taken[],
  ground: Ground,
  last: ReadonlyMap<string, Last>,
): Set<string> {
  const { view, heads, now } = ground;
  const told = new Set<string>();
  for (const one of stood) {
    const { box } = one;
    const was = last.get(box.id);
    if (!box.more) continue;
    // boxes keep their size while the camera moves
    if (!now.calm) {
      if (was?.told) told.add(box.id);
      continue;
    }
    if (was && !was.told && was.toldFor < now.hold) continue;
    const grown = cardOf({ ...one, box: { ...box, ...box.more } }, ground);
    const extra = was && !was.told ? spare : 0;
    const room = widened(grown, extra, extra);
    const others = taken.filter((other) => other.id !== box.id);
    const onHead =
      box.avoids && heads.some((head) => head.owner !== box.id && overlaps(room, head));
    if (!inside(grown, view) || onHead) continue;
    if (meetsAny(room, box.drift, others, was?.told ? now.stay : now.come)) continue;
    const own = taken.findIndex((other) => other.id === box.id);
    taken[own] = { ...taken[own]!, rect: joined(taken[own]!.rect, grown) };
    told.add(box.id);
  }
  return told;
}
