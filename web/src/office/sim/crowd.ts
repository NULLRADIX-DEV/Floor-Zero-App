import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { open } from '../floor/grid';
import type { Point } from '../floor/shapes';
import { wrap } from './angle';
import { apartAt, nearest, type Path } from './meeting';

export interface Walker extends Point {
  readonly id: string;
  readonly walking: boolean;
  readonly seatedDown: boolean;
  readonly heads: Point | null; // where a seat takes it
  readonly drift: Point; // metres per second
  readonly manners: Manners;
}

export interface Way {
  readonly speed: number; // metres per second
  readonly remaining: number;
  readonly goal: Point;
  ahead(distance: number): Point & { yaw?: number };
}

const apart = 0.53; // metres between two, a little more than shoulders need
const squeeze = 0.34; // for whoever has waited too long
export const nearGoal = 0.55; // metres from a goal within which somebody is in its way
const notice = 4.5; // metres within which somebody counts
const coast = 0.6; // seconds somebody off a way goes on
const rising = 1.2; // seconds to the end of a seat's way
const asides = [0, 0.15, -0.15, 0.3, -0.3, 0.45, -0.45, 0.62, -0.62, 0.8, -0.8];
const shares = [1, 0.7, 0.4, 0]; // of the walk
const settled = 0.8; // seconds until a step aside is made
const atGoal = 0.35; // metres over which a step aside is taken back
const asideRate = 5;
const parted = 3; // the moment by which two who are too close should be apart
const early = 0.6; // metres ahead at which a step aside has to fit too
const spare = 0.1; // metres of free floor beyond a step aside
const thinks = 3; // frames
const halt = 0.5; // seconds
const deadlock = 5; // seconds of waiting
const sticks = 1.5; // seconds somebody keeps to the side he stepped to
const backBy = 1.2; // metres beside the way per metre that is left
const bendSight = 0.6;
const asideMost = 0.7; // metres per second sideways

// seconds looked at, now first
export const times = [0, 0.25, 0.5, 0.8, 1.15, 1.55, 2];

const path = (): Path => times.map(() => ({ x: 0, z: 0 }));

// is there floor that far beside the way, here and a little further on
function room(way: Way): (off: number) => boolean {
  const spots = [way.ahead(0), way.ahead(Math.min(way.remaining, early))];
  return (off) =>
    spots.every(({ x, z, yaw = 0 }) =>
      [off, off + Math.sign(off) * spare].every((aside) =>
        open(x - Math.cos(yaw) * aside, z + Math.sin(yaw) * aside),
      ),
    );
}

// where somebody will be, as far as anybody can tell
function foresee(one: Walker, out: Path): void {
  const { heads, drift } = one;
  times.forEach((time, index) => {
    const at = out[index]!;
    const part = heads ? Math.min(1, time / rising) : 0;
    const gone = heads ? 0 : Math.min(coast, time);
    at.x = one.x + (heads ? (heads.x - one.x) * part : drift.x * gone);
    at.z = one.z + (heads ? (heads.z - one.z) * part : drift.z * gone);
  });
}

// how somebody on a way minds the others: steps aside early, slows, waits
export class Manners {
  most = 0; // metres per second to walk now
  asideX = 0; // metres to keep beside the way
  asideZ = 0;
  readonly plan = path(); // where it means to be, while it walks
  private readonly aside: Spring = { value: 0, speed: 0 };
  private chosen = 0; // metres to the right
  private leant = 0; // the side of the last step aside
  private leans = 0; // seconds it stays the side
  waited = 0; // seconds somebody stood on its way
  private fedUp = false; // waited so long that it squeezes past
  private holds = 0; // seconds somebody who stopped stays stopped
  private due = 0; // frames until it thinks again
  private pace = 1; // the share of the walk it chose
  private readonly points = shares.map(() =>
    times.map(() => ({ x: 0, z: 0, rightX: 0, rightZ: 0, keeps: 0 })),
  );
  private readonly tried = path();
  private readonly others: Path[] = [];
  private readonly keeps: number[] = []; // metres to stay off each of them
  private fits: boolean[] = []; // which steps aside there is floor for

  newWay(): void {
    this.waited = 0;
    this.fedUp = false;
    this.pace = 1;
    this.holds = 0;
    this.most = pace.walk;
    this.turnedOff();
  }

  // the way goes elsewhere, the step aside starts again from it
  turnedOff(): void {
    this.chosen = 0;
    this.due = 0;
    this.asideX = this.asideZ = 0;
    settle(this.aside, 0);
  }

  mind(me: Walker, crowd: readonly Walker[], way: Way, most: number, seconds: number): void {
    this.leans -= seconds;
    this.holds -= seconds;
    this.waited = this.pace === 0 ? this.waited + seconds : Math.max(0, this.waited - seconds / 4);
    this.fedUp = this.waited > pace.steadyPlace || (this.fedUp && this.waited > 0);
    // three frames are soon enough to think again
    this.due -= 1;
    if (this.due <= 0) {
      this.due = thinks;
      this.think(me, crowd, way, most);
    }
    // a stop is made at once, walking on comes softly
    this.most = Math.min(most * this.pace, this.most + pace.speedUp * seconds);
    const before = this.aside.value;
    pull(this.aside, this.chosen, asideRate, seconds);
    const made = asideMost * seconds;
    this.aside.value = before + Math.min(made, Math.max(-made, this.aside.value - before));
    this.aside.speed = Math.min(asideMost, Math.max(-asideMost, this.aside.speed));
    this.beside(way, asideMost * seconds);
  }

  private think(me: Walker, crowd: readonly Walker[], way: Way, most: number): void {
    const count = this.look(me, crowd, way.goal);
    let share = 1;
    let aside = 0;
    if (count > 0) {
      this.lay(way, most);
      const fits = room(way);
      this.fits = asides.map((beside) => beside === 0 || fits(beside));
      // what it did is likely still the best, so the others are given up early
      share = shares.indexOf(this.pace);
      aside = this.chosen;
      let least = this.cost(me, share, aside, count, Infinity);
      for (let index = 0; index < shares.length; index += 1) {
        for (const [side, beside] of asides.entries()) {
          if (!this.fits[side]) continue;
          const cost = this.cost(me, index, beside, count, least);
          if (cost >= least) continue;
          least = cost;
          share = index;
          aside = beside;
        }
      }
      this.try(me, share, aside);
      share = shares[share]!;
    }
    // a stop lasts a moment, or the legs would stutter
    if (share > 0 && this.holds > 0) share = 0;
    else if (share === 0 && this.pace > 0) this.holds = halt;
    this.chosen = aside;
    this.pace = share;
    if (aside !== 0) {
      this.leant = Math.sign(aside);
      this.leans = sticks;
    }
    this.keep(me, way, most * share, count);
  }

  // metres beside the way, as far as the floor is open there and a little further on
  private beside(way: Way, made: number): void {
    // taken back before the goal, or it would swing back hard
    const most = way.remaining * backBy;
    let value = Math.min(most, Math.max(-most, this.aside.value));
    const fits = room(way);
    while (value !== 0 && !fits(value)) value = Math.abs(value) < 0.05 ? 0 : value * 0.8;
    const { yaw = 0 } = way.ahead(0);
    // never a jump, the body would swing after it
    const toX = -Math.cos(yaw) * value - this.asideX;
    const toZ = Math.sin(yaw) * value - this.asideZ;
    const share = Math.min(1, made / (Math.hypot(toX, toZ) || 1));
    this.asideX += toX * share;
    this.asideZ += toZ * share;
  }

  // the paths of everybody near, and how far to stay off each
  private look(me: Walker, crowd: readonly Walker[], goal: Point): number {
    let count = 0;
    for (const one of crowd) {
      if (one === me || Math.abs(one.x - me.x) > notice || Math.abs(one.z - me.z) > notice)
        continue;
      const gives = this.fedUp && (one.walking || one.id !== 'ceo');
      // who waited long for the goal comes up to whoever stands beside it
      if (gives && !one.walking && Math.hypot(one.x - goal.x, one.z - goal.z) < nearGoal) continue;
      const theirs = (this.others[count] ??= path());
      if (one.walking) one.manners.plan.forEach((at, index) => Object.assign(theirs[index]!, at));
      else foresee(one, theirs);
      // two who cannot get round each other are let through in the end
      const through = gives && this.waited > deadlock;
      this.keeps[count] = through ? 0 : gives ? squeeze : apart;
      count += 1;
    }
    return count;
  }

  // the places on the way at each moment, for each speed
  private lay(way: Way, most: number): void {
    // bends slow the walk down, as the way is walked
    const turns = Math.abs(wrap((way.ahead(bendSight).yaw ?? 0) - (way.ahead(0).yaw ?? 0)));
    const walked = most * (1 - Math.min(0.45, turns * 0.35));
    shares.forEach((share, index) => {
      const lack = way.speed - walked * share;
      const change = Math.abs(lack) / pace.speedUp;
      times.forEach((time, moment) => {
        // the speed of now runs over into the wanted one
        const part = Math.min(time, change);
        const carried = lack * (part - (change === 0 ? 0 : part ** 2 / (2 * change)));
        const along = Math.min(way.remaining, walked * share * time + carried);
        const at = way.ahead(along);
        const out = this.points[index]![moment]!;
        const yaw = at.yaw ?? 0;
        out.x = at.x;
        out.z = at.z;
        out.rightX = -Math.cos(yaw);
        out.rightZ = Math.sin(yaw);
        out.keeps = Math.min(1, (way.remaining - along) / atGoal);
      });
    });
  }

  private try(me: Walker, share: number, beside: number): Path {
    const laid = this.points[share]!;
    const now = laid[0]!;
    // where it is now beside its way
    const offX = me.x - now.x;
    const offZ = me.z - now.z;
    for (let moment = 0; moment < times.length; moment += 1) {
      const from = laid[moment]!;
      const made = Math.min(1, times[moment]! / settled);
      const to = beside * from.keeps;
      const at = this.tried[moment]!;
      at.x = from.x + offX * (1 - made) + from.rightX * to * made;
      at.z = from.z + offZ * (1 - made) + from.rightZ * to * made;
    }
    return this.tried;
  }

  private cost(me: Walker, share: number, beside: number, count: number, least: number): number {
    // the right is where one passes, a mind once made up is kept
    let cost =
      Math.abs(beside) * (beside < 0 ? 1.3 : 1) +
      (1 - shares[share]!) * 1.6 +
      Math.abs(shares[share]! - this.pace) * 0.7 +
      Math.abs(beside - this.chosen) * 1.4 +
      // no dancing left and right
      (this.leans > 0 && beside * this.leant < 0 ? 1.4 : 0);
    if (cost >= least) return cost;
    const mine = this.try(me, share, beside);
    if (beside !== 0)
      for (let moment = 1; moment < times.length; moment += 2)
        if (!open(mine[moment]!.x, mine[moment]!.z)) return Infinity;
    for (let other = 0; other < count && cost < least; other += 1) {
      const { distance, time, now } = nearest(mine, this.others[other]!, times);
      const keep = this.keeps[other]!;
      if (distance >= keep + 0.1) continue;
      if (now < keep) cost += Math.max(0, keep - apartAt(mine, this.others[other]!, parted)) * 8;
      const soon = 1 / (time + 0.4);
      cost += (keep + 0.1 - distance) * 2 * soon;
      // getting away from somebody is never wrong
      if (distance < keep && distance < now - 0.01) cost += (6 + (keep - distance) * 60) * soon;
    }
    return cost;
  }

  // what it tells the others
  private keep(me: Walker, way: Way, speed: number, count: number): void {
    if (count === 0) {
      times.forEach((time, moment) => {
        const at = way.ahead(Math.min(way.remaining, speed * time));
        this.plan[moment]!.x = moment === 0 ? me.x : at.x;
        this.plan[moment]!.z = moment === 0 ? me.z : at.z;
      });
      return;
    }
    this.tried.forEach((at, moment) => Object.assign(this.plan[moment]!, at));
  }
}
