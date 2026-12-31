import { pace } from '../motion/pace';

export interface Step {
  ratio: number; // pixel ratio
  halfShadows: boolean; // shadows every second frame
}

const ratios = [1.5, 1, 0.8, 0.65];
const window = pace.qualityWindow * 1000;
const refresh = 1000 / pace.frameRate;
const shorter = 0.9; // a step down has to gain at least this

export class Quality {
  private readonly steps: readonly Step[];
  private rung = 0;
  private scripts = 0;
  private intervals = 0;
  private count = 0;
  private since = 0;
  private last = -Infinity;
  private slow = 0;
  private quickSince: number | null = null;
  private changedAt = -Infinity;
  private screen = refresh; // the interval no step can shorten
  private before: number | null = null; // the interval a step down started from
  private rose = false;
  private calm: number = pace.qualityCalm;
  private top = 0; // the best rung still tried
  private readonly failed = new Map<number, number>();

  constructor(deviceRatio: number) {
    const reachable = [...new Set(ratios.map((ratio) => Math.min(ratio, deviceRatio)))];
    this.steps = [
      ...reachable.map((ratio) => ({ ratio, halfShadows: false })),
      { ratio: reachable.at(-1)!, halfShadows: true },
    ];
  }

  get step(): Step {
    return this.steps[this.rung]!;
  }

  // another size costs another time, what failed may hold now
  resized(): void {
    this.screen = refresh;
    this.calm = pace.qualityCalm;
    this.top = 0;
    this.failed.clear();
    this.before = null;
    this.forget();
  }

  // script and interval of one frame in milliseconds, the new step when it changes
  take(script: number, interval: number, now: number): Step | null {
    if (interval > pace.stalledFrame * 1000) return null;
    // nothing was drawn for a while, what was before says nothing
    if (now - this.last > window) this.forget();
    this.last = now;
    if (this.count === 0) this.since = now;
    this.scripts += script;
    this.intervals += interval;
    this.count += 1;
    if (now - this.since < window) return null;
    return this.judge(this.scripts / this.count, this.intervals / this.count, now);
  }

  private judge(script: number, interval: number, now: number): Step | null {
    this.scripts = this.intervals = this.count = 0;
    this.screen = Math.max(refresh, Math.min(this.screen, interval));
    const late = interval > this.screen * pace.rateMiss;
    this.slow = late && interval > pace.slowFrame * 1000 ? this.slow + 1 : 0;
    if (late || script >= pace.quickFrame * 1000) this.quickSince = null;
    else this.quickSince ??= this.since;
    if (now - this.changedAt < pace.qualityHold * 1000) return null;

    const before = this.before;
    this.before = null;
    // the step gained nothing: it is the screen that sets this pace
    if (before !== null && interval > before * shorter) {
      this.screen = interval;
      return this.move(this.rung - 1, now);
    }
    if (this.slow >= 3) return this.down(interval, now);
    if (this.quickSince !== null && now - this.quickSince >= this.calm * 1000) return this.up(now);
    return null;
  }

  private down(interval: number, now: number): Step | null {
    if (this.rung + 1 >= this.steps.length) return null;
    // a step up that did not hold is tried later, the second time not again
    if (this.rose) {
      const times = (this.failed.get(this.rung) ?? 0) + 1;
      this.failed.set(this.rung, times);
      if (times > 1) this.top = this.rung + 1;
      this.calm *= 2;
    }
    this.rose = false;
    this.before = interval;
    return this.move(this.rung + 1, now);
  }

  private up(now: number): Step | null {
    if (this.rung <= this.top) return null;
    this.rose = true;
    return this.move(this.rung - 1, now);
  }

  private move(rung: number, now: number): Step {
    this.rung = rung;
    this.changedAt = now;
    this.forget();
    return this.step;
  }

  private forget(): void {
    this.scripts = this.intervals = this.count = this.slow = 0;
    this.quickSince = null;
  }
}
