import { nodeOf, rectOf, standing, trackOf, type PlaceKey } from './places.svelte';
import type { Spot } from './rules';

export interface Subject {
  id: string; // of the sentence, question, approval or order
  personId: string | undefined;
  helena: string | undefined;
}

export interface End {
  seen: () => DOMRect | null;
  track: () => DOMRect | null; // while a copy is on its way
  node?: () => HTMLElement | undefined;
  isThing: boolean; // met in its middle, a line of text at its left edge
  arrival: 'new' | 'kept' | 'count' | 'none';
}

// room for a copy that lands with its words on those of the goal
const headHeight = 40;
const heads = {
  card: { left: 4, top: 7 }, // its title stands inside the padding
  todo: { left: -39, top: -10 }, // the box of the copy lands on the box of the row
};

type Shape = (rect: DOMRect | null) => DOMRect | null;

const headOf =
  ({ left, top }: { left: number; top: number }): Shape =>
  (rect) =>
    rect && new DOMRect(rect.x + left, rect.y + top, rect.width - left, headHeight);

const whole: Shape = (rect) => rect;

// a row that still glides to its new place may end up out of sight
function isSettled(node: Element | undefined): boolean {
  return !node?.closest('li')?.getAnimations().length;
}

function placed(key: PlaceKey, arrival: End['arrival'], isThing = false, shape = whole): End {
  return {
    seen: () => (isSettled(nodeOf(key)) ? shape(rectOf(key)) : null),
    track: () => shape(trackOf(key)),
    node: () => nodeOf(key),
    isThing,
    arrival,
  };
}

function thing(kind: 'person' | 'desk', id: string | undefined): End {
  const where = () => (id ? standing({ kind, id }) : null);
  return { seen: where, track: where, isThing: true, arrival: 'kept' };
}

export function endOf(spot: Spot, { id, personId, helena }: Subject): End {
  switch (spot) {
    case 'chat-line':
    case 'chat-nav':
      return placed(spot, 'count', true); // only there a number turns over
    case 'todo-nav':
      return placed(spot, 'none', true);
    case 'entry':
      return placed(`entry:${id}`, 'new');
    case 'card':
      return placed(`card:${id}`, 'new', false, headOf(heads.card));
    case 'todo':
      return placed(`todo:${id}`, 'kept', false, headOf(heads.todo));
    case 'helena':
      return thing('person', helena);
    case 'person':
    case 'desk':
      return thing(spot, personId);
  }
}
