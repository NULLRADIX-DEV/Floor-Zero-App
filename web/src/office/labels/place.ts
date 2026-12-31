import { glides, meetsAny, type Taken } from './ahead';
import {
  askedRank,
  focusRank,
  importantRank,
  rectOf,
  shiftOf,
  waitRank,
  type Head,
  type LabelBox,
  type Spot,
} from './boxes';
import { inside, overlaps, widened, type Rect } from './rects';
import { pushOf, spotsOf } from './spots';

export interface Last extends Spot {
  shown: boolean;
  told: boolean;
  spoken: boolean;
  since: number; // seconds since shown or hidden
  moved: number; // seconds at this spot
  toldFor: number; // seconds with or without the work
  spokenFor: number; // seconds with or without the bubble
}

// seconds, what is looked ahead and how long things stay
export interface Now {
  stay: number; // a name that stands gives way this early
  come: number; // and comes or moves only where it can stay this long
  hold: number; // shown or hidden at least
  calm: boolean; // the camera rests, only then do names come back
}

export const atOnce: Now = { stay: 0, come: 0, hold: 0, calm: true };

// pixels it takes more to come back or down, so it does not leave again at once
const spare = 6;
const close = 2; // steps above the head

export interface Ground {
  heads: readonly Head[];
  view: Rect;
  now: Now;
  standing: readonly Taken[]; // where the shown names are drawn
}

export const onKeptHead = (rect: Rect, owner: string, heads: readonly Head[]) =>
  heads.some((head) => head.kept && head.owner !== owner && overlaps(rect, head));

export function place(
  box: LabelBox,
  taken: readonly Taken[],
  { heads, view, now, standing }: Ground,
  was: Last | undefined,
): Spot | undefined {
  const spots = spotsOf(box);
  const push = pushOf(box, view);
  const rectAt = (spot: Spot) => rectOf(box, shiftOf(box, spot), push);
  const held = was?.shown
    ? spots.find(({ level, side }) => level === was.level && side === was.side)
    : undefined;
  // coming or moving wants room to spare
  const roomFor = (spot: Spot) => {
    const extra = was && spot !== held ? spare : 0;
    // a step up has no height to spare
    return widened(rectAt(spot), extra, 0);
  };
  // an ordinary name does not move to where another one stands
  const others = box.rank < importantRank ? standing.filter((other) => other.id !== box.id) : [];
  const open = (spot: Spot, seconds: number) => {
    const rect = rectAt(spot);
    const from = box.from && rectOf(box, box.from);
    return (
      inside(rect, view) &&
      !onKeptHead(rect, box.id, heads) &&
      !meetsAny(roomFor(spot), box.drift, taken, seconds) &&
      (spot === held || !meetsAny(rectAt(spot), box.drift, others, now.stay)) &&
      (!from || glides(from, rect, box.drift, taken, now.stay))
    );
  };
  const onHead = (spot: Spot) =>
    box.avoids && heads.some((head) => head.owner !== box.id && overlaps(roomFor(spot), head));
  // the focused one is placed first, only the visited one steps off a head behind it
  if (box.rank >= focusRank) {
    const visited = heads.some((head) => head.kept && head.owner === box.id);
    const beside = visited
      ? spots.find((spot) => inside(rectAt(spot), view) && !onHead(spot))
      : undefined;
    return beside ?? spots[0];
  }
  const clear = (spot: Spot) => open(spot, now.come) && !onHead(spot);
  const waits = box.rank >= waitRank;
  // a waiting name is readable even where nothing is clear
  const anyhow = () =>
    waits
      ? spots.find((spot) => {
          const rect = rectAt(spot);
          return (
            inside(rect, view) &&
            !onKeptHead(rect, box.id, heads) &&
            !meetsAny(rect, box.drift, taken, now.stay)
          );
        })
      : undefined;

  // a move nobody asks for crosses nobody who stands
  const stood = standing.filter((other) => other.id !== box.id);
  const free = (spot: Spot) =>
    !box.from || glides(rectOf(box, box.from), rectAt(spot), box.drift, stood, now.stay);

  // close above the head counts more than a free head or time to spare
  const low = spots.filter(({ level }) => level <= close);
  const best = () => low.find(clear) ?? (waits ? undefined : spots.find(clear));
  const soon = () => spots.find((spot) => open(spot, now.stay));

  if (held) {
    const rested = now.calm && was!.moved >= now.hold;
    const before = spots.slice(0, spots.indexOf(held));
    const better = rested
      ? (before.find((spot) => free(spot) && clear(spot)) ??
        (held.level > close
          ? before.find((spot) => free(spot) && open(spot, now.come))
          : undefined))
      : undefined;
    if (better) return better;
    if (waits && open(held, now.stay)) return held;
    if (open(held, now.come) && !(rested && onHead(held) && spots.some(clear))) return held;
    const moved = best() ?? (waits ? undefined : spots.find((spot) => open(spot, now.come)));
    return moved ?? (open(held, now.stay) ? held : soon()) ?? anyhow();
  }

  const asked = box.rank >= askedRank;
  if (!asked && !(now.calm && (was?.since ?? Infinity) >= now.hold)) return undefined;
  const found = best();
  if (found || box.rank < importantRank) return found;
  return soon() ?? anyhow();
}
