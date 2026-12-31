import type { AnimationConfig } from 'svelte/animate';
import { timing } from './timing';

type Clearness = (left: number) => number;

const gliding = new WeakMap<Element, { since: number; clearness: Clearness }>();

export function shift(
  node: Element,
  { from, to }: { from: DOMRect; to: DOMRect },
): AnimationConfig {
  const { move, ease } = timing();
  const x = from.left - to.left;
  const y = from.top - to.top;
  const clearness = clearnessOf(Math.abs(y) > from.height * 1.2, leftAt(node, move, ease));
  gliding.set(node, { since: performance.now(), clearness });
  return {
    duration: move,
    easing: ease,
    css: (_done, left) =>
      // a filter, so that it does not overrule a row that still appears
      `transform: translate(${x * left}px, ${y * left}px); filter: opacity(${clearness(left)})`,
  };
}

// how clear the row is where an earlier glide is cut off
function leftAt(node: Element, move: number, ease: (part: number) => number): number {
  const last = gliding.get(node);
  if (!last) return 1;
  return last.clearness(1 - ease(Math.min(1, (performance.now() - last.since) / move)));
}

// a row that passes others is gone while it crosses them, so that no text lies on text
function clearnessOf(passes: boolean, began: number): Clearness {
  return (left) =>
    passes ? Math.max(0, began * (4 * left - 3), 1 - 8 * left) : began + (1 - began) * (1 - left);
}
