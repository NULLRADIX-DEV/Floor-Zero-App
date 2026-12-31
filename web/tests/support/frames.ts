import { timing } from '../../src/motion/timing';

export interface Seen {
  time: number;
  x: number;
  y: number;
  width: number;
  opacity: number;
}

export async function frames(count: number): Promise<void> {
  for (let index = 0; index < count; index += 1) await new Promise(requestAnimationFrame);
}

export async function calm(): Promise<void> {
  await document.fonts.ready;
  await frames(2);
}

export function see(element: Element): Seen {
  const { x, y, width } = element.getBoundingClientRect();
  const opacity = Number(getComputedStyle(element).opacity);
  return { time: Number(document.timeline.currentTime), x, y, width, opacity };
}

export const resting = (element: Element) => element.getAnimations().length === 0;

export async function watch(
  element: Element,
  seen: Seen[],
  done: () => boolean = () => resting(element),
): Promise<void> {
  do {
    await frames(1);
    if (element.isConnected) seen.push(see(element));
  } while (element.isConnected && !done());
}

const between = (one: Seen, other: Seen) => Math.hypot(one.x - other.x, one.y - other.y);

// The curve is steepest at its start, so no honest step is larger than its first one.
export function jumps(
  seen: readonly Seen[],
  way: number,
  duration = timing().move,
  fade = timing().ease,
) {
  const steps = seen.slice(1).map((now, index) => {
    const last = seen[index]!;
    const part = (now.time - last.time) / duration;
    return {
      place: between(now, last) - way * timing().ease(part),
      opacity: Math.abs(now.opacity - last.opacity) - fade(part),
    };
  });
  return {
    place: Math.max(...steps.map((step) => step.place)),
    opacity: Math.max(...steps.map((step) => step.opacity)),
  };
}
