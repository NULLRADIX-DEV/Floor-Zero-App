import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { keepingOff, nearestOpen } from '../floor/grid';
import { route, type Route } from '../floor/route';
import type { Point } from '../floor/shapes';
import { wrap } from './angle';

const there = 0.004;
const bendSight = 0.6;
const clearOf = 0.5; // metres a way round somebody stays off them
const known = new Map<string, Route>();

function straight(from: Point, to: Point): Route {
  const [x, z] = [to.x - from.x, to.z - from.z];
  const length = Math.hypot(x, z);
  return {
    length,
    at(distance) {
      const part = length === 0 ? 1 : Math.min(1, Math.max(0, distance / length));
      return { x: from.x + x * part, z: from.z + z * part, yaw: Math.atan2(x, z) };
    },
  };
}

// most ways start and end where somebody rests, so they are worth keeping
export function wayTo(from: Point, to: Point): Route {
  const start = nearestOpen(from.x, from.z) ?? from;
  const goal = nearestOpen(to.x, to.z) ?? to;
  const key = [start.x, start.z, goal.x, goal.z].map((value) => value.toFixed(2)).join();
  let way = known.get(key);
  if (!way) {
    way = route(start, goal) ?? straight(start, goal);
    if (known.size >= 3000) known.clear();
    known.set(key, way);
  }
  return way;
}

// a way that stays off those who stand about, null when there is none
export function wayRound(from: Point, to: Point, standing: readonly Point[]): Route | null {
  const start = nearestOpen(from.x, from.z) ?? from;
  const goal = nearestOpen(to.x, to.z) ?? to;
  return keepingOff(standing, clearOf, [start, goal], () => route(start, goal));
}

// somebody on the floor: a place on a way, and what keeps them beside it for a moment
export class Travel {
  speed = 0; // along the way
  heading = 0;
  private way: Route | null = null;
  private along = 0;
  private atX = 0;
  private atZ = 0;
  private readonly asideX: Spring = { value: 0, speed: 0 };
  private readonly asideZ: Spring = { value: 0, speed: 0 };

  get x(): number {
    return this.atX + this.asideX.value;
  }

  get z(): number {
    return this.atZ + this.asideZ.value;
  }

  get walking(): boolean {
    return this.way !== null;
  }

  // where it looks: as far ahead as its body turns late
  get facing(): number {
    if (!this.way) return this.heading;
    return this.way.at(this.along + (this.speed * 2) / pace.turnRate).yaw;
  }

  get remaining(): number {
    return this.way ? this.way.length - this.along : 0;
  }

  // where the way leads that far ahead
  ahead(distance: number): Point & { yaw?: number } {
    return this.way ? this.way.at(this.along + distance) : this;
  }

  get goal(): Point {
    return this.way ? this.way.at(this.way.length) : this;
  }

  // stands here, moving that fast
  place(x: number, z: number, fastX = 0, fastZ = 0): void {
    this.way = null;
    this.speed = Math.hypot(fastX, fastZ);
    if (this.speed > 0) this.heading = Math.atan2(fastX, fastZ);
    this.atX = x;
    this.atZ = z;
    settle(this.asideX, 0);
    settle(this.asideZ, 0);
  }

  // counts as standing at another place, what still swings out stays
  anchor(x: number, z: number): void {
    this.atX = x;
    this.atZ = z;
  }

  // leaves from here and keeps the momentum
  take(way: Route): void {
    const [x, z] = [this.x, this.z];
    const fastX = Math.sin(this.heading) * this.speed;
    const fastZ = Math.cos(this.heading) * this.speed;
    const start = way.at(0);
    this.way = way;
    this.along = 0;
    this.atX = start.x;
    this.atZ = start.z;
    this.heading = start.yaw;
    this.asideX.value = x - start.x;
    this.asideZ.value = z - start.z;
    this.asideX.speed += fastX - Math.sin(start.yaw) * this.speed;
    this.asideZ.speed += fastZ - Math.cos(start.yaw) * this.speed;
  }

  // most: speed the walker wants, asideX and asideZ: how far beside the way
  step(seconds: number, most: number, asideX = 0, asideZ = 0): void {
    pull(this.asideX, asideX, pace.turnRate, seconds);
    pull(this.asideZ, asideZ, pace.turnRate, seconds);
    if (!this.way) return;

    const bend = Math.abs(
      wrap(this.way.at(this.along + bendSight).yaw - this.way.at(this.along).yaw),
    );
    const brake =
      Math.sqrt(2 * pace.slowDown * this.remaining + pace.lastStretch ** 2) - pace.lastStretch;
    // what swings beside the way costs way ahead, or the two add up to more than a walk
    const [sin, cos] = [Math.sin(this.heading), Math.cos(this.heading)];
    const ahead = this.asideX.speed * sin + this.asideZ.speed * cos;
    const side = this.asideX.speed * cos - this.asideZ.speed * sin;
    const limit = Math.max(most, pace.walk);
    const wanted = Math.min(
      most * (1 - Math.min(0.45, bend * 0.35)),
      brake,
      Math.max(0, Math.sqrt(Math.max(0, limit * limit - side * side)) - ahead),
    );
    // a way shorter than the brake needs a firmer one
    this.speed += Math.min(
      pace.speedUp * seconds,
      Math.max(-3 * pace.slowDown * seconds, wanted - this.speed),
    );
    this.along = Math.min(this.way.length, this.along + this.speed * seconds);
    const point = this.way.at(this.along);
    this.atX = point.x;
    this.atZ = point.z;
    this.heading = point.yaw;
    if (this.remaining <= there) this.arrive(this.way);
  }

  // ends exactly on the way, what momentum is left swings out
  private arrive(way: Route): void {
    const end = way.at(way.length);
    this.asideX.value += this.atX - end.x;
    this.asideZ.value += this.atZ - end.z;
    this.asideX.speed += Math.sin(this.heading) * this.speed;
    this.asideZ.speed += Math.cos(this.heading) * this.speed;
    this.atX = end.x;
    this.atZ = end.z;
    this.speed = 0;
    this.way = null;
  }
}
