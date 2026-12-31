import { frames } from './frames';

const step = 1000 / 60;
const second = 60;

// Animations and frame callbacks move by one fixed step per real frame, however late that frame comes
export function steppedClock() {
  const realFrame = window.requestAnimationFrame.bind(window);
  const realAnimate = Element.prototype.animate;
  const ages = new Map<Animation, number>();
  let now = Number(document.timeline.currentTime);
  let waiting: FrameRequestCallback[] = [];
  let stopped = false;
  let held = false;

  function hold(animation: Animation): void {
    if (ages.has(animation) || animation.playState === 'finished') return;
    ages.set(animation, 0);
    animation.pause();
    animation.currentTime = 0;
    Object.defineProperty(animation, 'startTime', {
      configurable: true,
      get: () => now - ages.get(animation)!,
      set(start: number) {
        ages.set(animation, now - start);
        animation.currentTime = now - start;
      },
    });
  }

  // settles once the finish event of an animation that ends here has arrived
  function advance(animation: Animation): Promise<unknown> | void {
    // finished or cancelled by the code under test
    if (animation.playState !== 'paused') return void ages.delete(animation);
    const age = ages.get(animation)! + step * animation.playbackRate;
    ages.set(animation, age);
    // summed steps fall a hair short of the end
    if (age < Number(animation.effect!.getComputedTiming().endTime) - step / 2) {
      animation.currentTime = age;
      return;
    }
    const arrived = new Promise((heard) =>
      animation.addEventListener('finish', heard, { once: true }),
    );
    animation.finish();
    return arrived;
  }

  // one step between two real frames, after what the callbacks of the first one did
  function frame(): void {
    if (stopped) return;
    const due = waiting;
    waiting = [];
    for (const callback of due) callback(now);
    setTimeout(advanceAll);
  }

  async function advanceAll(): Promise<void> {
    if (stopped) return;
    if (held) return void realFrame(frame);
    now += step;
    // one at its end is no longer listed, so the known ones are kept here
    const known = [...ages.keys()];
    document.getAnimations().forEach(hold);
    await Promise.all(known.map(advance));
    realFrame(frame);
  }

  window.requestAnimationFrame = (callback) => waiting.push(callback);
  Element.prototype.animate = function (...args) {
    const animation = realAnimate.apply(this, args);
    hold(animation);
    return animation;
  };
  Object.defineProperty(document.timeline, 'currentTime', { configurable: true, get: () => now });
  realFrame(frame);

  return {
    // for what takes real time, such as a new window size
    async standingStill(work: () => Promise<unknown>): Promise<void> {
      held = true;
      await work();
      held = false;
    },
    stop(): void {
      stopped = true;
      window.requestAnimationFrame = realFrame;
      Element.prototype.animate = realAnimate;
      delete (document.timeline as { currentTime?: unknown }).currentTime;
    },
  };
}

export async function until(done: () => boolean, limit = second): Promise<void> {
  for (let frame = 0; !done(); frame += 1) {
    if (frame === limit) throw new Error(`still waiting after ${limit} frames: ${done}`);
    await frames(1);
  }
}
