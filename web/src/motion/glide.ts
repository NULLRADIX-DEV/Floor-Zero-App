import { tick } from 'svelte';
import { timing } from './timing';

const topOf = (node: Element) => node.getBoundingClientRect().top;
const scrolls = (node: Element) => /auto|scroll/.test(getComputedStyle(node).overflowY);

function below(node: Element): Element[] {
  const found: Element[] = [];
  for (let at: Element | null = node; at && !scrolls(at); at = at.parentElement)
    for (let next = at.nextElementSibling; next; next = next.nextElementSibling) found.push(next);
  return found;
}

// Lets everything below follow when a node changes its height
export async function glideBelow(node: Element, change: () => void): Promise<void> {
  const nodes = below(node);
  const before = nodes.map(topOf);
  change();
  await tick();

  const { move } = timing();
  if (move === 0) return;
  const after = nodes.map(topOf);
  const easing = getComputedStyle(document.documentElement).getPropertyValue('--ease');

  nodes.forEach((moved, index) => {
    const way = before[index]! - after[index]!;
    if (way === 0 || Math.min(before[index]!, after[index]!) > innerHeight) return;
    const transform = [`translateY(${way}px)`, 'translateY(0)'];
    // Adds up with a glide that still runs
    moved.animate({ transform }, { duration: move, easing, composite: 'add' });
  });
}
