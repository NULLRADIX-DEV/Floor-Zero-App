import { pace } from '../../motion/pace';
import { ease } from '../figure/ease';
import type { Side } from '../figure/legs';
import { soleAt, soleOf } from '../figure/sole';
import { wrap } from './angle';
import { Clearance } from './clearance';
import type { Guide, Hips, Stand } from './guide';
import type { Shoe } from './shoe';

const { sin, cos, min, max, abs, hypot } = Math;

const sides = [0, 1] as const;
const stance = 0.137; // metres a foot stands beside the middle
const close = 0.03; // metres a foot may miss its place
const turnedOff = 0.2; // radians
const ahead = 0.6; // radians a foot lands turned ahead of the hips at most
const reach = 0.27; // metres a foot lands ahead of the hips at most
const uncrossed = 0.1; // metres a foot lands at least on its side of the other one
const inTheWay = 1.5; // metres of way a detour of a metre is worth
const turnFirst = 0.3; // metres of way a radian towards its side is worth

export const other = (leg: Side): Side => (leg === 0 ? 1 : 0);
export const outwards = (leg: Side) => (leg === 0 ? 1 : -1);
const stand = (): Stand => ({ x: 0, z: 0, yaw: 0 });

// where the feet of one person belong when they step
export class Footfall {
  private readonly goal = stand();
  private readonly middle = stand();
  private readonly hips = stand();
  private readonly sole = soleAt();
  private readonly clearance: Clearance;

  constructor(
    private readonly shoes: readonly [Shoe, Shoe],
    private readonly scale: number,
  ) {
    this.clearance = new Clearance(scale);
  }

  // the foot that has to step next, null when both are in place
  next(guide: Guide, latest: Side | null): Side | null {
    const [left, right] = sides.map((leg) => this.lack(leg, guide)) as [number, number];
    if (left === 0 && right === 0) return null;
    if (left === 0 || right === 0) return left === 0 ? 1 : 0;
    if (latest !== null) return other(latest);
    return this.worth(1, guide) > this.worth(0, guide) ? 1 : 0;
  }

  // sends a stepping foot to its place, seconds: 0 when it starts
  lead(leg: Side, guide: Guide, seconds: number): void {
    const { swing } = this.shoes[leg];
    if (seconds > 0) {
      swing.pass(seconds);
      if (swing.gone >= 0.6) return;
    }
    const step = this.time(guide);
    this.aim(leg, guide, seconds > 0 ? swing.left : step);
    this.makeRoom(leg);
    swing.headFor(this.goal, seconds);
    swing.goRound(this.clearance, seconds);
    if (seconds === 0) swing.time(step);
  }

  // a foot in the air never gets into the standing one, whoever leads it
  keepApart(leg: Side, hips: Hips, seconds: number): void {
    const standing = this.shoes[other(leg)];
    if (!standing.planted) return;
    this.clearance.of(standing.at);
    this.shoes[leg].keepOff(this.clearance, hips, seconds);
  }

  private time(guide: Guide): number {
    return guide.seat ? pace.step : pace.step - pace.stepHurry * guide.hurry;
  }

  // metres and turn to its place, 0 when it is near enough
  private lack(leg: Side, guide: Guide): number {
    const { at } = this.shoes[leg];
    this.aim(leg, guide, this.time(guide));
    const way = hypot(this.goal.x - at.x, this.goal.z - at.z);
    const turn = abs(wrap(this.goal.yaw - at.yaw));
    return way < close && turn < turnedOff ? 0 : way + 0.2 * turn;
  }

  // the foot on the side of the turn or with further to go, unless the other one is in its way
  private worth(leg: Side, guide: Guide): number {
    const { goal, clearance } = this;
    const { at } = this.shoes[leg];
    const lack = this.lack(leg, guide);
    const turn = outwards(leg) * wrap(goal.yaw - at.yaw);
    const moved = this.makeRoom(leg);
    const round = min(clearance.detour(at, goal, 1), clearance.detour(at, goal, -1));
    return lack + turnFirst * turn - inTheWay * (moved + round);
  }

  // where this foot belongs when it lands after that time
  private aim(leg: Side, guide: Guide, seconds: number): void {
    const { goal, middle, hips, sole } = this;
    guide.after(seconds, hips, false);
    if (guide.stands) {
      this.shoes[leg].posed(goal);
      return;
    }
    if (guide.seat && this.shoes[leg].seated) {
      guide.after(seconds, middle, true);
      soleOf(guide.seat, leg, sole);
      this.put(middle, middle.yaw, sole.x * this.scale, sole.z * this.scale);
      goal.yaw = middle.yaw + sole.yaw;
      return;
    }
    // between the hips of its landing and those of the next one
    guide.after(seconds + 0.5 * this.time(guide), middle, false);
    const [x, z] = [middle.x - hips.x, middle.z - hips.z];
    const share = min(1, reach / (hypot(x, z) || 1));
    middle.x = hips.x + x * share;
    middle.z = hips.z + z * share;
    goal.yaw = hips.yaw + max(-ahead, min(ahead, wrap(middle.yaw - hips.yaw)));
    this.put(middle, goal.yaw, outwards(leg) * stance, 0);
  }

  private put(from: Stand, yaw: number, across: number, along: number): void {
    this.goal.x = from.x + across * cos(yaw) + along * sin(yaw);
    this.goal.z = from.z - across * sin(yaw) + along * cos(yaw);
  }

  // moves the goal out of the other shoe and to its own side, gives the metres
  private makeRoom(leg: Side): number {
    const { goal, hips, clearance } = this;
    const { ground } = this.shoes[other(leg)];
    clearance.of(ground);
    const side = outwards(leg);
    const [farX, farZ] = [goal.x - ground.x, goal.z - ground.z];
    const far = hypot(farX, farZ) || 1;
    // a shoe far from the hips steps on soon, so it is only kept clear of
    const near = 1 - ease(0.2, 0.4, hypot(ground.x - hips.x, ground.z - hips.z));
    let x = near * side * cos(goal.yaw) + ((1 - near) * farX) / far;
    let z = ((1 - near) * farZ) / far - near * side * sin(goal.yaw);
    const length = hypot(x, z) || 1;
    x /= length;
    z /= length;
    const aside = near * max(0, uncrossed - farX * x - farZ * z);
    goal.x += x * aside;
    goal.z += z * aside;
    const out = clearance.outside(goal, x, z);
    goal.x += x * out;
    goal.z += z * out;
    return aside + out;
  }
}
