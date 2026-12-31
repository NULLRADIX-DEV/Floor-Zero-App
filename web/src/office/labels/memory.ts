import type { Placed } from './arrange';
import type { Last } from './place';

// what a name did last, and for how long it has been so
export class Memory {
  private kept: Last = {
    shown: false,
    level: 0,
    side: 0,
    told: false,
    spoken: false,
    since: Infinity,
    moved: Infinity,
    toldFor: Infinity,
    spokenFor: Infinity,
  };
  private named = false; // has been asked for at all

  get last(): Last | undefined {
    return this.named ? this.kept : undefined;
  }

  get shown(): boolean {
    return this.kept.shown;
  }

  get told(): boolean {
    return this.kept.told;
  }

  // seconds since it was hidden
  get away(): number {
    return this.kept.shown ? 0 : this.kept.since;
  }

  // the youngest change
  get age(): number {
    const { since, moved, toldFor, spokenFor } = this.kept;
    return Math.min(since, moved, toldFor, spokenFor);
  }

  tick(seconds: number): void {
    this.kept.since += seconds;
    this.kept.moved += seconds;
    this.kept.toldFor += seconds;
    this.kept.spokenFor += seconds;
  }

  take({ shown, level, side, told, bubble }: Placed, asked: boolean): void {
    const was = this.kept;
    const spoken = !!bubble;
    this.named ||= asked;
    // one that fades stays as it looks
    const keeps = !shown;
    this.kept = {
      shown,
      level: keeps ? was.level : level,
      side: keeps ? was.side : side,
      told: keeps ? was.told : told,
      spoken: keeps ? was.spoken : spoken,
      since: shown === was.shown ? was.since : 0,
      moved: keeps || (level === was.level && side === was.side) ? was.moved : 0,
      toldFor: keeps || told === was.told ? was.toldFor : 0,
      spokenFor: keeps || spoken === was.spoken ? was.spokenFor : 0,
    };
  }
}
