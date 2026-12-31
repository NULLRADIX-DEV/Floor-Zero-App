import type { Drift } from './ahead';

const resting = 30; // pixels per second, the tail of a glide is calm

// the camera moves what is on screen as a whole, a walker only itself
export class Calm {
  private quiet = Infinity;
  private place = '';
  private sent = false; // the camera is on its way to another place
  rests = true;

  // a new place sends the camera off before anything on screen has moved
  head(place: string): void {
    if (place === this.place) return;
    this.rests = !this.place;
    this.sent = !!this.place;
    this.quiet = this.place ? 0 : Infinity;
    this.place = place;
  }

  // a hand that turns pauses now and then, a glide to a place ends once
  step(drifts: readonly Drift[], seconds: number, rest: number): boolean {
    const after = this.sent ? rest / 2 : rest * 2;
    const speeds = drifts.map(({ x, y }) => Math.hypot(x, y)).sort((a, b) => a - b);
    this.quiet = (speeds[speeds.length >> 1] ?? 0) > resting ? 0 : this.quiet + seconds;
    this.rests = this.quiet >= after;
    if (this.rests) this.sent = false;
    return this.rests;
  }
}
