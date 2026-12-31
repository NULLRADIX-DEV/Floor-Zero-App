import { timing } from './timing';

// how a goal shows itself while a copy flies to it, it stays usable all along
const looks = {
  // new: comes in as the copy goes
  new: [{ opacity: 0 }, { opacity: 0, offset: 0.5 }, { opacity: 1, offset: 0.68 }, { opacity: 1 }],
  // was there before: steps back for the copy
  kept: [
    { opacity: 1 },
    { opacity: 0.2, offset: 0.15 },
    { opacity: 0.2, offset: 0.5 },
    { opacity: 1, offset: 0.9 },
    { opacity: 1 },
  ],
  // a number turns over when the copy is there
  count: [
    { opacity: 1, translate: '0 0' },
    { opacity: 0.2, translate: '0 0', offset: 0.15 },
    { opacity: 0.2, translate: '0 6px', offset: 0.4 },
    { opacity: 1, translate: '0 0', offset: 0.75 },
    { opacity: 1, translate: '0 0' },
  ],
} satisfies Record<string, Keyframe[]>;

export function receive(node: Element, look: keyof typeof looks): () => void {
  const animation = node.animate(looks[look], timing().slow);
  return () => animation.cancel();
}
