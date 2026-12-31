import { pace } from '../../motion/pace';
import { open, openByHand } from '../floor/grid';
import type { Point } from '../floor/shapes';
import { brake } from './braking';
import { passRound, type Somebody } from './passing';

export interface Steer {
  x: number;
  z: number;
  run: boolean; // x and z are already floor directions
}

// the CEO moved by hand
export class Steering {
  heading = 0;
  private input: Steer | null = null;
  readonly fast = { x: 0, z: 0 }; // metres per second
  readonly goes = { x: 0, z: 0 }; // the same, turned round the people in the way

  get held(): boolean {
    return this.input !== null;
  }

  get moving(): boolean {
    return this.held || this.fast.x !== 0 || this.fast.z !== 0;
  }

  take(input: Steer | null): void {
    this.input = input && (input.x !== 0 || input.z !== 0) ? input : null;
    if (this.input) this.heading = Math.atan2(this.input.x, this.input.z);
  }

  // takes over somebody who is already moving
  carry(fastX: number, fastZ: number): void {
    this.fast.x = fastX;
    this.fast.z = fastZ;
    this.goes.x = fastX;
    this.goes.z = fastZ;
  }

  // the direction that is pressed, 0 without
  towards(x: number, z: number): number {
    return this.input ? this.input.x * x + this.input.z * z : 0;
  }

  stop(): void {
    this.input = null;
    this.carry(0, 0);
  }

  // slides along things: what is not free is tried with x and z on their own
  step(at: Point, seconds: number, others: readonly Somebody[] = []): void {
    const { input, fast } = this;
    const most = input?.run ? pace.run : pace.stroll;
    const scale = input ? most / Math.max(1, Math.hypot(input.x, input.z)) : 0;
    const lackX = (input?.x ?? 0) * scale - fast.x;
    const lackZ = (input?.z ?? 0) * scale - fast.z;
    const change = (input ? pace.speedUp : pace.slowDown) * seconds;
    const part = Math.min(1, change / (Math.hypot(lackX, lackZ) || 1));
    fast.x += lackX * part;
    fast.z += lackZ * part;
    if (!input && Math.hypot(fast.x, fast.z) < pace.crawl) this.stop();

    // from a place that is not open every way out is good
    const stuck = !open(at.x, at.z);
    if (!stuck) brake(at, fast);
    const { goes } = this;
    goes.x = fast.x;
    goes.z = fast.z;
    passRound(at, goes, others);
    if (!stuck) brake(at, goes);
    const x = at.x + goes.x * seconds;
    const z = at.z + goes.z * seconds;
    if (stuck || openByHand(at, { x, z })) {
      at.x = x;
      at.z = z;
      return;
    }
    if (openByHand(at, { x, z: at.z })) at.x = x;
    else fast.x = goes.x = 0;
    if (openByHand(at, { x: at.x, z })) at.z = z;
    else fast.z = goes.z = 0;
  }
}
