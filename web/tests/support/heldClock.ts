import { vi } from 'vitest';
import { timing } from '../../src/motion/timing';
import { frames } from './frames';

// The time the app reads off the page, its events and its frames stands until the test moves it
export function heldClock() {
  // whole milliseconds, so that sums of them stay exact
  let now = Math.ceil(performance.now());
  const frame = window.requestAnimationFrame.bind(window);
  const spies = [
    vi.spyOn(performance, 'now').mockImplementation(() => now),
    vi.spyOn(Event.prototype, 'timeStamp', 'get').mockImplementation(() => now),
    vi
      .spyOn(window, 'requestAnimationFrame')
      .mockImplementation((callback) => frame(() => callback(now))),
  ];
  return {
    pass(milliseconds: number): void {
      now += milliseconds;
    },
    // what is on the screen is looked at, then stands there for the guard time
    async rest(): Promise<void> {
      await frames(2);
      now += timing().guard;
    },
    stop: () => spies.forEach((spy) => spy.mockRestore()),
  };
}
