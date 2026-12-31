import { pace } from '../../motion/pace';
import type { Point } from '../floor/shapes';

const clamp = (value: number) => Math.min(pace.slowDown, Math.max(-pace.slowDown, value));

// where a body goes, and where it will be in a moment
export class Drift {
  x = 0; // metres per second
  z = 0;
  private gainX = 0; // of the speed, per second
  private gainZ = 0;

  // moved that far in this frame
  track(x: number, z: number, seconds: number): void {
    const [fastX, fastZ] = [x / seconds, z / seconds];
    this.gainX = clamp((fastX - this.x) / seconds);
    this.gainZ = clamp((fastZ - this.z) / seconds);
    this.x = fastX;
    this.z = fastZ;
  }

  // moves out by the way of that time, stops: metres until it stands, null when nobody knows
  ahead(out: Point, seconds: number, stops: number | null): void {
    // whoever is about to stop puts his feet where he will stand
    const gained = stops === null ? Math.min(seconds, pace.foresight) ** 2 / 2 : 0;
    const x = this.x * seconds + this.gainX * gained;
    const z = this.z * seconds + this.gainZ * gained;
    const way = Math.hypot(x, z);
    const share = way > 0 ? Math.min(stops ?? way, way) / way : 0;
    out.x += x * share;
    out.z += z * share;
  }
}
