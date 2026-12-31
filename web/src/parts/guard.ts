import { timing } from '../motion/timing';

const near = 8;

interface Click {
  x: number;
  y: number;
}

let last: (Click & { at: number }) | undefined;
let guarded: (Click & { since: number }) | undefined;
let closesOnly = false;

const isRepeated = ({ clientX, clientY, timeStamp }: MouseEvent) =>
  guarded !== undefined &&
  timeStamp - guarded.since < timing().guard &&
  Math.hypot(clientX - guarded.x, clientY - guarded.y) <= near;

function checkClick(event: MouseEvent): void {
  const isKeyboard = event.detail === 0;
  if (isKeyboard) return;

  if (closesOnly || isRepeated(event)) {
    event.preventDefault();
    event.stopImmediatePropagation();
  } else last = { x: event.clientX, y: event.clientY, at: event.timeStamp };
}

addEventListener('pointerdown', () => (closesOnly = false), true);
addEventListener('click', checkClick, true);

// Something else lies there now, a double click must not hit it
export function guardLastClick(): void {
  const now = performance.now();
  if (last && now - last.at < timing().guard) guarded = { ...last, since: now };
}

// For the pointerdown that closes something, its click does nothing else
export function closeOnly(): void {
  closesOnly = true;
}

export interface Stillness {
  allows: (event: Event) => boolean;
  stop: () => void;
}

// Allows what was seen in one place for the guard time
export function stillness(node: Element): Stillness {
  let place: DOMRect | undefined;
  let since = Infinity;

  let frame = requestAnimationFrame(function look() {
    const now = node.getBoundingClientRect();
    if (!place || Math.hypot(now.x - place.x, now.y - place.y) > near) {
      place = now;
      since = performance.now();
    }
    frame = requestAnimationFrame(look);
  });

  return {
    allows: (event) => event.timeStamp - since >= timing().guard,
    stop: () => cancelAnimationFrame(frame),
  };
}
