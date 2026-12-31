import type { Attachment } from 'svelte/attachments';
import type { TransitionConfig } from 'svelte/transition';
import { timing } from './timing';

export function fromRight(_node: Element): TransitionConfig {
  const { move, ease } = timing();
  return { duration: move, easing: ease, css: (_shown, hidden) => `translate: ${hidden * 100}% 0` };
}

// Rides along when something on the right takes or frees room, share: how much of it
export function ridesAlong(room: () => number, share = 1): Attachment<HTMLElement> {
  return (node) => {
    let before: number | undefined;
    $effect(() => {
      const now = room();
      const way = before === undefined ? 0 : (now - before) * share;
      before = now;
      const { move } = timing();
      if (!way || !move) return;
      const easing = getComputedStyle(node).getPropertyValue('--ease');
      const transform = [`translateX(${way}px)`, 'translateX(0)'];
      node.animate({ transform }, { duration: move, easing, composite: 'add' });
    });
  };
}
