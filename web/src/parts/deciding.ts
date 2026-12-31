import { announce } from '../frame/announce.svelte';
import { guardLastClick, stillness, type Stillness } from './guard';

const spacebar = 'Mit der Leertaste bestätigen.';

// For buttons that decide: no multi click, and only after they were seen at rest
export function deciding() {
  let still: Stillness | undefined;
  let row: Element | undefined;
  let hint: HTMLElement | undefined;

  function watch(node: Element): () => void {
    row = node;
    const restart = () => {
      still?.stop();
      still = stillness(node);
    };
    restart();
    // while the window is hidden nobody has seen them
    document.addEventListener('visibilitychange', restart);
    return () => {
      document.removeEventListener('visibilitychange', restart);
      still?.stop();
      hint?.remove();
    };
  }

  function allows(event: MouseEvent): boolean {
    if (event.detail > 1 || !still?.allows(event)) return false;
    // the buttons go, a second click must not hit what takes their place
    guardLastClick();
    return true;
  }

  // Enter does nothing here on purpose, but says so
  function noEnter(event: KeyboardEvent): void {
    if (event.key !== 'Enter') return;
    event.preventDefault();
    if (!row || hint?.isConnected) return;
    hint = document.createElement('span');
    hint.className = 'caption spacebar';
    hint.style.cssText = 'display:block;flex-basis:100%;grid-column:1/-1';
    hint.textContent = spacebar;
    row.append(hint);
    announce(spacebar);
  }

  return { watch, allows, noEnter };
}
