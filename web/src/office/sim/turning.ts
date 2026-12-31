import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import type { Side } from '../figure/legs';
import { wrap } from './angle';

const rightRound = 2.6; // radians from which both ways round are as good

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value));

// how a body turns: softly, and no faster than its feet can follow
export class Turning {
  left = 0; // radians until it looks where it wants to
  private readonly now: Spring = { value: 0, speed: 0 };
  private readonly later: Spring = { value: 0, speed: 0 };
  private round = 0; // 1 to the left, -1 to the right, while it turns right round

  get yaw(): number {
    return this.now.value;
  }

  get speed(): number {
    return this.now.speed;
  }

  set(yaw: number): void {
    settle(this.now, yaw);
  }

  // swinging: the foot in the air
  step(wanted: number, seconds: number, swinging: Side | null): void {
    const { now } = this;
    const { value, speed } = now;
    this.left = this.wayTo(wanted, swinging);
    pull(now, value + this.left, pace.turnRate, seconds);
    const gain = pace.turnUp * seconds;
    const most = clamp(speed + gain, 0, pace.turnMost);
    const least = clamp(speed - gain, -pace.turnMost, 0);
    now.value = value + clamp(now.value - value, least * seconds, most * seconds);
    now.speed = clamp(now.speed, least, most);
  }

  // the yaw it will have
  after(seconds: number): number {
    const { later } = this;
    later.value = -this.left;
    later.speed = this.speed;
    pull(later, 0, pace.turnRate, seconds);
    const most = pace.turnMost * seconds;
    return this.yaw + clamp(later.value + this.left, -most, most);
  }

  // right round it goes away from the foot that lands next
  private wayTo(wanted: number, swinging: Side | null): number {
    const way = wrap(wanted - this.yaw);
    if (Math.abs(way) < rightRound) {
      this.round = 0;
      return way;
    }
    if (this.round === 0) this.round = swinging === null ? Math.sign(way) : 2 * swinging - 1;
    return this.round === Math.sign(way) ? way : way + 2 * Math.PI * this.round;
  }
}
