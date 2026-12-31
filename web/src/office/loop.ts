import { pace } from '../motion/pace';

export interface Steps {
  settle(): void; // everything stands where it belongs now
  simulate(seconds: number): void;
  camera(seconds: number): void;
  changed(): boolean; // asked only while motion is off
  views(seconds: number): void;
  effects(seconds: number): void;
  draw(): void;
  labels(seconds: number): void;
  drawn(script: number, interval: number): void; // milliseconds a picture cost
}

export interface Display {
  request(frame: (time: number) => void): number; // time in milliseconds
  cancel(handle: number): void;
  hidden(): boolean;
  now(): number;
  watch(changed: () => void): () => void; // the page is hidden or shown, returns the end
}

const page: Display = {
  request: (frame) => requestAnimationFrame(frame),
  cancel: (handle) => cancelAnimationFrame(handle),
  hidden: () => document.hidden,
  now: () => performance.now(),
  watch(changed) {
    document.addEventListener('visibilitychange', changed);
    return () => document.removeEventListener('visibilitychange', changed);
  },
};

const sampled = 60; // refreshes the rate is measured from

export class Loop {
  private handle: number | null = null;
  private readonly unwatch: () => void;
  private readonly intervals: number[] = [];
  private refreshed: number | null = null;
  private ran = 0;
  private waited = 0;
  private fresh = true;
  private dirty = true;
  private moving = true;
  private paused = false;
  private gone = false;

  constructor(
    private readonly steps: Steps,
    private readonly display: Display = page,
  ) {
    this.unwatch = display.watch(() => this.wake());
    this.wake();
  }

  pause(resting: boolean): void {
    this.paused = resting;
    this.wake();
  }

  motion(on: boolean): void {
    this.moving = on;
    this.dirty = true;
  }

  redraw(): void {
    this.dirty = true;
  }

  destroy(): void {
    if (this.gone) return;
    this.gone = true;
    this.unwatch();
    this.wake();
  }

  private get resting(): boolean {
    return this.gone || this.paused || this.display.hidden();
  }

  private wake(): void {
    if (this.resting) {
      if (this.handle !== null) this.display.cancel(this.handle);
      this.handle = null;
      this.refreshed = null;
      this.fresh = true;
    } else this.handle ??= this.display.request(this.tick);
  }

  private readonly tick = (time: number): void => {
    // asked first, so a step that throws is reported and the next frame still comes
    this.handle = this.display.request(this.tick);
    const gap = this.refreshed === null ? 0 : (time - this.refreshed) / 1000;
    this.refreshed = time;
    if (gap > pace.longGap) this.fresh = true;
    else if (gap > 0) this.sample(gap);

    this.waited += 1;
    if (!this.fresh && this.waited < this.every()) return;
    this.waited = 0;
    const since = time - this.ran;
    this.ran = time;
    if (this.fresh) return this.present();
    const from = this.display.now();
    if (this.advance(Math.min(since / 1000, pace.longestStep)))
      this.steps.drawn(this.display.now() - from, since);
  };

  private present(): void {
    this.steps.settle();
    if (this.resting) return;
    this.fresh = false;
    this.dirty = true;
    this.picture(0);
  }

  private advance(seconds: number): boolean {
    this.steps.simulate(seconds);
    return !this.resting && this.picture(seconds);
  }

  // true when a whole picture was drawn
  private picture(seconds: number): boolean {
    const { steps } = this;
    steps.camera(seconds);
    if (this.resting || !(this.moving || this.dirty || steps.changed())) return false;
    this.dirty = false;
    for (const step of [steps.views, steps.effects, steps.draw, steps.labels]) {
      step.call(steps, seconds);
      if (this.resting) return false;
    }
    return true;
  }

  private sample(gap: number): void {
    this.intervals.push(gap);
    if (this.intervals.length > sampled) this.intervals.shift();
  }

  // every n-th refresh, so that at least pace.frameRate stay
  private every(): number {
    if (this.intervals.length === 0) return 1;
    // the short intervals are the screen's, the long ones were our own work
    const sorted = [...this.intervals].sort((a, b) => a - b);
    const rate = 1 / sorted[Math.floor(sorted.length / 4)]!;
    return Math.max(1, Math.floor((rate + pace.rateSlack) / pace.frameRate));
  }
}
