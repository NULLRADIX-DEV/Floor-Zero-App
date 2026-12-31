import { writingFields } from '../parts/fields';
import type { Stage, StageTarget } from '../stage/stage';

export type PlaceKey =
  'chat-line' | 'chat-nav' | 'todo-nav' | `entry:${string}` | `card:${string}` | `todo:${string}`;

const known = new Map<PlaceKey, Set<HTMLElement>>();
let stage: Pick<Stage, 'where'> | undefined;

export function place(key: PlaceKey | null) {
  return (node: HTMLElement): (() => void) | void => {
    if (!key) return;
    const nodes = known.get(key) ?? new Set();
    known.set(key, nodes.add(node));
    return () => {
      nodes.delete(node);
      if (!nodes.size && known.get(key) === nodes) known.delete(key);
    };
  };
}

export function standsOn(next: Pick<Stage, 'where'> | undefined): void {
  stage = next;
}

const isInWindow = (x: number, y: number) =>
  x >= 0 && y >= 0 && x <= innerWidth && y <= innerHeight;

// neither scrolled away nor behind something
function isUncovered(node: Element): boolean {
  const { x, y, width, height } = node.getBoundingClientRect();
  const [across, down] = [x + width / 2, y + height / 2];
  if (!isInWindow(across, down)) return false;
  const top = document.elementFromPoint(across, down);
  return node.contains(top);
}

const isDrawn = (node: Element) => node.checkVisibility() && !node.closest('[inert]');

export function nodeOf(key: PlaceKey): HTMLElement | undefined {
  return [...(known.get(key) ?? [])].find((node) => isDrawn(node) && isUncovered(node));
}

// the chat line is met where one writes
function rectIn(key: PlaceKey, node: HTMLElement): DOMRect {
  const field = key === 'chat-line' ? node.querySelector(writingFields) : null;
  return (field ?? node).getBoundingClientRect();
}

export function rectOf(key: PlaceKey): DOMRect | null {
  const node = nodeOf(key);
  return node ? rectIn(key, node) : null;
}

// where a goal is on its way, also while it still slides into sight
export function trackOf(key: PlaceKey): DOMRect | null {
  const node = [...(known.get(key) ?? [])].find(isDrawn);
  return node ? rectIn(key, node) : null;
}

export function standing(target: StageTarget): DOMRect | null {
  const rect = stage?.where(target) ?? null;
  return rect && isInWindow(rect.x + rect.width / 2, rect.y + rect.height / 2) ? rect : null;
}
