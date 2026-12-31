import type { TransitionConfig } from 'svelte/transition';
import { lift } from './lift';
import { timing } from './timing';

export function appear(node: HTMLElement, { y = 8 } = {}): () => TransitionConfig {
  let putBack: (() => void) | undefined;

  const turn = ({ direction }: { direction: 'in' | 'out' }): TransitionConfig => {
    putBack?.();
    putBack = direction === 'out' ? lift(node) : undefined;

    const { quick, move, ease } = timing();
    return {
      duration: direction === 'out' ? quick : move,
      easing: ease,
      // `translate` adds up with the `transform` of `shift`
      css: (shown, hidden) => `opacity: ${shown}; translate: 0 ${hidden * y}px`,
    };
  };
  // Svelte passes the direction, its types do not say so
  return turn as () => TransitionConfig;
}
