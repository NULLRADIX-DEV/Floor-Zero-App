export interface Timing {
  quick: number;
  move: number;
  slow: number;
  guard: number;
  ease: (part: number) => number;
}

let known: Timing | undefined;

export function timing(): Timing {
  return (known ??= readTokens());
}

export const glide = (part: number) => part * part * (3 - 2 * part);

export function setMotion(on: boolean): void {
  if (on) delete document.documentElement.dataset.motion;
  else document.documentElement.dataset.motion = 'off';
  known = undefined;

  if (on) return;
  for (const animation of document.getAnimations())
    if (animation.effect?.getComputedTiming().endTime !== Infinity) animation.finish();
}

export function milliseconds(time: string): number {
  return parseFloat(time) * (time.endsWith('ms') ? 1 : 1000);
}

export function curve(bezier: string): (part: number) => number {
  const [x1, y1, x2, y2] = bezier.match(/-?[\d.]+/g)!.map(Number) as [
    number,
    number,
    number,
    number,
  ];
  const along = (one: number, two: number, at: number) =>
    3 * one * at * (1 - at) ** 2 + 3 * two * at ** 2 * (1 - at) + at ** 3;

  return (part) => {
    if (part <= 0) return 0;
    if (part >= 1) return 1;
    let low = 0;
    let high = 1;
    for (let round = 0; round < 24; round += 1) {
      const middle = (low + high) / 2;
      if (along(x1, x2, middle) < part) low = middle;
      else high = middle;
    }
    return along(y1, y2, low);
  };
}

function readTokens(): Timing {
  const styles = getComputedStyle(document.documentElement);
  const token = (name: string) => styles.getPropertyValue(name).trim();
  return {
    quick: milliseconds(token('--move-quick')),
    move: milliseconds(token('--move')),
    slow: milliseconds(token('--move-slow')),
    guard: milliseconds(token('--guard')),
    ease: curve(token('--ease')),
  };
}
