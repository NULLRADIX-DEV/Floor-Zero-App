import { setMotion, timing } from '../../src/motion/timing';
import { guardLastClick } from '../../src/parts/guard';

export const guardTime = () => new Promise((done) => setTimeout(done, timing().guard + 50));

// Clicks take their time on a busy machine
export function setGuard(milliseconds: number | undefined): void {
  const { style } = document.documentElement;
  if (milliseconds === undefined) style.removeProperty('--guard');
  else style.setProperty('--guard', `${milliseconds}ms`);
  setMotion(false);
}

let away = -1000;

// The parts remember the place of the last click, also over two tests
export function forgetLastClick(): void {
  // a new place each time, the guard of the call before would swallow the same one
  away -= 100;
  const far = { detail: 1, clientX: away, clientY: away, bubbles: true };
  document.body.dispatchEvent(new MouseEvent('click', far));
  guardLastClick();
}
