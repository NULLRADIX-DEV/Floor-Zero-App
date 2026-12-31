import { tick } from 'svelte';

// for what takes the place of a focused control: the new one gets the focus
export function handOver() {
  let expected = false;
  return {
    expect: () => void (expected = true),
    take(node: HTMLElement): void {
      if (!expected) return;
      expected = false;
      void tick().then(() => {
        const at = document.activeElement;
        if (!at || at === document.body) node.focus();
      });
    },
  };
}
