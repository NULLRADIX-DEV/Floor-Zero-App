import { untrack } from 'svelte';
import type { Attachment } from 'svelte/attachments';
import { SvelteMap } from 'svelte/reactivity';
import { rectOf, type Place } from './place';
import { glide, timing } from './timing';

export interface Flight {
  key: string;
  from: Place;
  to: Place;
  look: 'bubble' | 'card' | 'tick';
  text: string;
  centred?: boolean; // on a thing, a line of text is met at its left edge
  gentle?: boolean; // eases out of its start too, for a long way the eye shall follow
}

interface Copy extends Flight {
  start: DOMRect;
}

interface Pose {
  x: number;
  y: number;
  size: number;
}

const atOnce = 6;
const readable = 280;
const frame = 1000 / 60;

export const copies = new SvelteMap<string, Copy>();

export function fly(flight: Flight): void {
  const flying = copies.get(flight.key);
  if (timing().slow === 0 || (!flying && copies.size >= atOnce)) return;

  const start = flying?.start ?? rectOf(flight.from);
  const { to, gentle } = flight;
  if (start) copies.set(flight.key, { ...(flying ?? flight), to, gentle, start });
}

export function travel(copy: Copy): Attachment<HTMLElement> {
  return (node) => untrack(() => launch(node, copy));
}

function launch(node: HTMLElement, copy: Copy): void {
  const goal = rectOf(copy.to);
  const earlier = node.getAnimations();
  if (!earlier.length) node.style.maxWidth = `${Math.max(goal?.width ?? 0, readable)}px`;

  const from = poseIn(earlier.length ? node.getBoundingClientRect() : copy.start, node);
  const opacity = Number(getComputedStyle(node).opacity);
  const aim = goal && poseIn(goal, node, copy.centred);
  const { move, slow } = timing();
  const flight = aim
    ? node.animate(way(node, from, aim, opacity, slow, easeOf(copy)), slow)
    : node.animate(fading(from, opacity), move);

  flight.startTime = document.timeline.currentTime;
  for (const animation of earlier) animation.cancel();
  node.style.translate = '';
  flight.onfinish = () => {
    if (copies.get(copy.key) === copy) copies.delete(copy.key);
  };
  if (aim) follow(node, copy, flight, aim);
}

const easeOf = ({ gentle }: Flight) => (gentle ? glide : timing().ease);

function follow(node: HTMLElement, copy: Copy, flight: Animation, aim: Pose): void {
  const ease = easeOf(copy);
  const beside = { x: 0, y: 0 };
  let done = 0;

  requestAnimationFrame(function step() {
    if (copies.get(copy.key) !== copy || !node.isConnected || done === 1) return;
    const goal = rectOf(copy.to);
    if (!goal) return launch(node, copy);

    const now = ease(flight.effect!.getComputedTiming().progress!);
    const share = (now - done) / (1 - done);
    const { x, y } = poseIn(goal, node, copy.centred);
    beside.x += (x - aim.x - beside.x) * share;
    beside.y += (y - aim.y - beside.y) * share;
    done = now;

    node.style.translate = `${beside.x}px ${beside.y}px`;
    requestAnimationFrame(step);
  });
}

function poseIn(place: DOMRect, node: HTMLElement, centred?: boolean): Pose {
  const styles = getComputedStyle(node);
  const width = parseFloat(styles.width);
  const height = parseFloat(styles.height);
  const size = Math.min(1, place.width / width, place.height / height);
  return {
    x: centred ? place.left + (place.width - width) / 2 : place.left - (width * (1 - size)) / 2,
    y: place.top + (place.height - height) / 2,
    size,
  };
}

// keeps a copy between the sides of the window, or of where it starts and lands
function sidesFor(from: Pose, to: Pose, width: number): (x: number, size: number) => number {
  const spare = (size: number) => (width * (1 - size)) / 2;
  const lowest = Math.min(0, ...[from, to].map(({ x, size }) => x + spare(size)));
  const highest = Math.max(innerWidth, ...[from, to].map(({ x, size }) => x + width - spare(size)));
  return (x, size) => Math.max(lowest - spare(size), Math.min(x, highest - width + spare(size)));
}

function way(
  node: HTMLElement,
  from: Pose,
  to: Pose,
  opacity: number,
  duration: number,
  ease: (part: number) => number,
): Keyframe[] {
  const lift = 1 - Math.max(from.size, to.size);
  const last = Math.ceil(duration / frame);
  const inside = sidesFor(from, to, node.offsetWidth);

  return Array.from({ length: last + 1 }, (_, index) => {
    const part = index / last;
    const done = ease(part);
    const along = (one: number, two: number) => one + (two - one) * done;
    const size = along(from.size, to.size) + lift * 4 * done * (1 - done);
    return {
      transform: transformOf({
        x: inside(along(from.x, to.x), size),
        y: along(from.y, to.y),
        size,
      }),
      opacity: Math.min(1, opacity + part * 20, (1 - part) * 3),
    };
  });
}

function fading(from: Pose, opacity: number): Keyframe[] {
  const transform = transformOf(from);
  return [
    { transform, opacity },
    { transform, opacity: 0 },
  ];
}

function transformOf({ x, y, size }: Pose): string {
  return `translate(${x}px, ${y}px) scale(${size})`;
}
