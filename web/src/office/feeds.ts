import { pace } from '../motion/pace';
import { daylight, type Daylight } from './scene/effects/daylight';
import type { BoardNumbers } from './scene/surfaces/numberBoard';
import type { Company } from './sim/shapes';
import type { OfficePlan, OfficeState } from './state';

export interface Fed {
  boards(plan: OfficePlan | null, numbers: BoardNumbers): void;
  daylight(day: Daylight): void;
  glow(): void;
}

// what the office is told only now and then
export class Feeds {
  private state: OfficeState | null = null;
  private boardsAt = -Infinity;
  private daylightAt = -Infinity;
  private told = '';
  private archive = 0;
  private near: string | null = null;

  constructor(
    private readonly now: () => Date,
    private readonly company: Pick<Company, 'counts'> & { nearby(): string | null },
    private readonly fed: Fed,
    private readonly nearby: (person: string | null) => void,
  ) {}

  take(state: OfficeState): void {
    this.state = state;
  }

  // somebody to talk to, only while walking
  meet(walking: boolean): void {
    const near = walking ? this.company.nearby() : null;
    if (near === this.near) return;
    this.near = near;
    this.nearby(near);
  }

  // tells what is due, true when the picture changes by it
  update(): boolean {
    const now = this.now();
    const sun = this.sun(now);
    const boards = this.boards(now.getTime());
    return sun || boards;
  }

  private sun(now: Date): boolean {
    if (now.getTime() - this.daylightAt < pace.daylightEvery * 1000) return false;
    this.daylightAt = now.getTime();
    this.fed.daylight(daylight(now));
    return true;
  }

  private boards(now: number): boolean {
    if (now - this.boardsAt < pace.boardEvery * 1000) return false;
    this.boardsAt = now;
    const counts = this.company.counts();
    // somebody came back from the archive
    if (counts.archive < this.archive) this.fed.glow();
    this.archive = counts.archive;
    const plan = this.state?.plan ?? null;
    const doneToday = this.state?.doneToday ?? 0;
    const needsYou = this.state?.needsYou ?? 0;
    const numbers = { ...counts, doneToday, needsYou };
    const told = JSON.stringify([plan, numbers]);
    if (told === this.told) return false;
    this.told = told;
    this.fed.boards(plan, numbers);
    return true;
  }
}
