import { pace } from '../../motion/pace';
import type { Route } from '../floor/route';
import type { Pose, PoseId } from '../figure/poseId';
import { scaleOf } from '../figure/skeleton';
import type { Point, Seat, Spot } from '../floor/shapes';
import { randomOf } from '../random';
import type { FigureLook } from '../state';
import { wrap } from './angle';
import type { Steering } from './ceo';
import { Manners, nearGoal, times, type Walker } from './crowd';
import { Drift } from './drift';
import { Feet } from './feet';
import { BodyGuide } from './guide';
import { Moment } from './moment';
import { Posture } from './posture';
import type { Figure } from './shapes';
import { headingAt, hipsDown, isBehind, pathAt, SitValue } from './sitting';
import { Travel, wayRound, wayTo } from './travel';
import { Turning } from './turning';

const mostGlance = 1.1; // radians the head turns to somebody
const clearBy = 0.55; // metres nobody is to come past somebody getting up
const soon = 1.4; // seconds of the others' ways that are looked at
const tooClose = 0.35;
const lastTurn = 0.3; // metres before the goal
const longestRound = 4; // metres a way round may add
const looksRound = 0.5; // seconds between two thoughts about a way round
const patience = 1.5; // seconds somebody waits on a way before he is walked round
const sees = 3; // metres of the way ahead that are looked at
const inTheWayOf = 0.48; // metres from the way at which somebody standing blocks it
const aroundTheBack = 1; // metres an entry behind the chair counts as longer

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value));
const keyOf = (spot: Spot) => spot.seat?.id ?? spot.id;
const distance = (a: Point, b: Point) => Math.hypot(a.x - b.x, a.z - b.z);

// how many may still look for a new way in this frame
export interface Turns {
  left: number;
}

const unlimited: Turns = { left: Infinity };

// one person: rests, rises, walks and sits down
export class Body implements Figure, Walker {
  x = 0;
  y = 0;
  z = 0;
  yaw = 0;
  speed = 0;
  hand = false;
  awake = 0;
  private target: Spot | null = null;
  private topSpeed: number = pace.walk;
  private readonly travel = new Travel();
  readonly sit = new SitValue();
  readonly turning = new Turning();
  readonly posture: Posture;
  private readonly moment = new Moment<Body>();
  readonly manners = new Manners();
  private looked = 0; // seconds until the way ahead is looked at again
  private heldUp = 0; // seconds somebody waited to get up
  private readonly spotOnPath = { x: 0, z: 0 };
  private readonly moved = { x: 0, z: 0 };
  private bound: string | null = null; // where the way leads
  // taken from the first step towards it until standing beside it again
  usedSeat: Seat | null = null;
  entry: Point | null = null;
  startYaw = 0;
  sitting = false; // on the way down
  stops: number | null = null; // metres until it stands
  wanted = 0; // yaw
  readonly drift = new Drift();
  readonly feet: Feet;
  private readonly guide = new BodyGuide(this);

  constructor(
    readonly id: string,
    public look: FigureLook,
  ) {
    this.feet = new Feet(scaleOf(id));
    this.posture = new Posture(randomOf(`body:${id}`)() * 6);
  }

  get pose() {
    return this.posture.pose;
  }

  // false while there is no place for them
  get placed(): boolean {
    return this.target !== null;
  }

  get seated(): number {
    return this.sit.value;
  }

  get speech(): string {
    return this.moment.speech;
  }

  // whom it talks to
  set partner(other: Body | null) {
    this.moment.partner = other;
  }

  get walking(): boolean {
    return this.travel.walking;
  }

  get seatedDown(): boolean {
    return this.sit.value === 1;
  }

  // where a seat takes it
  get heads(): Point | null {
    if (!this.usedSeat || this.sit.value === 1) return null;
    return this.sitting ? this.usedSeat : this.entry;
  }

  get spot(): Spot | null {
    const target = this.target;
    if (!target || this.travel.walking) return null;
    if (this.usedSeat)
      return this.sit.value === 1 && target.seat?.id === this.usedSeat.id ? target : null;
    return !target.seat && this.bound === target.id ? target : null;
  }

  // where it wants to be and what it does there
  aim(spot: Spot, pose: PoseId, topSpeed: number = pace.walk): void {
    this.target = spot;
    this.topSpeed = topSpeed;
    if (spot.seat) {
      this.posture.standing = 'stand';
      this.posture.side = null;
      this.posture.seated = pose === 'talk' ? 'talkSeated' : pose;
    } else {
      this.posture.standing = pose;
      this.posture.side = spot.pair === null ? null : Number(spot.id > spot.pair);
    }
  }

  // lets go of the goal, steering takes over the momentum
  release(steering: Steering): void {
    this.target = null;
    this.bound = null;
    if (!this.travel.walking) return;
    steering.carry(
      Math.sin(this.travel.heading) * this.travel.speed,
      Math.cos(this.travel.heading) * this.travel.speed,
    );
    this.travel.place(this.travel.x, this.travel.z);
  }

  say(text: string): void {
    this.moment.say(text);
  }

  feel(feeling: PoseId, seconds: number): void {
    this.posture.feel(feeling, true);
    this.moment.feel(seconds);
  }

  calm(): void {
    this.moment.calm();
  }

  greet(other: Body): void {
    this.moment.greet(other);
  }

  // true when a bubble has just gone
  pass(seconds: number): boolean {
    return this.moment.pass(seconds);
  }

  // at the goal at once, nothing left to play; a bubble stays when asked
  settle(time: number, bubble = false): void {
    const target = this.target;
    this.calm();
    if (!bubble) this.moment.hush();
    this.bound = target ? keyOf(target) : null;
    this.speed = 0;
    let { yaw } = this.turning;
    if (target?.seat) {
      this.usedSeat = target.seat;
      this.entry = this.usedSeat.entries[0]!;
      this.sit.set(1);
      this.travel.place(this.entry.x, this.entry.z);
      yaw = this.startYaw = this.usedSeat.yaw;
    } else {
      this.usedSeat = null;
      this.sit.set(0);
      if (target) {
        this.travel.place(target.x, target.z);
        if (Number.isFinite(target.yaw)) yaw = target.yaw;
      }
    }
    this.turning.set(yaw);
    this.put();
    this.attend();
    this.posture.settle(time, this.sit.value);
    this.feet.settle();
  }

  step(
    time: number,
    seconds: number,
    crowd: readonly Body[],
    steering: Steering | null,
    turns: Turns = unlimited,
  ): void {
    const lastX = this.x;
    const lastZ = this.z;
    this.pass(seconds);
    const onWay = this.travel.walking;
    if (this.usedSeat) this.stepSeat(seconds, crowd, steering, turns);
    else if (steering?.moving) this.drive(steering, seconds, crowd);
    else this.stepFloor(seconds, crowd, turns);

    this.wanted = this.wantedYaw(steering);
    this.turning.step(this.wanted, seconds, this.feet.swinging);
    this.put();
    this.speed = Math.hypot(this.x - lastX, this.z - lastZ) / seconds;
    this.attend();
    this.posture.sit = this.sit.value;
    const left = this.toStop(onWay, steering);
    this.posture.step(time, seconds, this.speed, Math.abs(this.turning.speed), this.y, left);
    this.stops = left;
    this.drift.track(this.x - lastX, this.z - lastZ, seconds);
    this.feet.step(seconds, this, this.pose, this.guide);
  }

  // metres until it stands, null when nobody knows
  private toStop(onWay: boolean, steering: Steering | null): number | null {
    if (this.usedSeat) return null;
    if (onWay) return this.travel.remaining;
    return steering?.held ? null : this.speed ** 2 / (2 * pace.slowDown);
  }

  private put(): void {
    let x = this.travel.x;
    let z = this.travel.z;
    if (this.usedSeat) {
      pathAt(this.spotOnPath, this.usedSeat, this.entry!, this.sit.value);
      x += this.spotOnPath.x - this.entry!.x;
      z += this.spotOnPath.z - this.entry!.z;
    }
    this.x = x;
    this.z = z;
    this.y = this.usedSeat ? this.usedSeat.height * hipsDown(this.sit.value) : 0;
    this.yaw = this.turning.yaw;
  }

  private attend(): void {
    const other = this.moment.turnedTo;
    this.posture.glance =
      other && !this.travel.walking
        ? clamp(wrap(this.angleTo(other) - this.yaw), -mostGlance, mostGlance)
        : null;
    this.posture.feeling = this.moment.feels;
  }

  private angleTo(other: Point): number {
    return Math.atan2(other.x - this.x, other.z - this.z);
  }

  private wantedYaw(steering: Steering | null): number {
    if (this.usedSeat) return headingAt(this.usedSeat, this.startYaw, this.sit.value);
    if (steering?.moving) return this.bentWay(steering);
    const { walking, remaining, facing } = this.travel;
    const other = walking ? null : this.moment.turnedTo;
    if (other) return this.angleTo(other);
    // turns into its place on the last steps already
    const arrives = walking && remaining < lastTurn && !this.target?.seat;
    if (walking && !arrives) return facing;
    const spot = arrives ? this.target : this.spot;
    return spot && Number.isFinite(spot.yaw) ? spot.yaw : this.turning.yaw;
  }

  // he looks where his momentum takes him, and a good part ahead into where he wants to go
  private bentWay({ heading }: Steering): number {
    return Math.atan2(
      this.drift.x + pace.bend * Math.sin(heading),
      this.drift.z + pace.bend * Math.cos(heading),
    );
  }

  private stepSeat(
    seconds: number,
    crowd: readonly Body[],
    steering: Steering | null,
    turns: Turns,
  ): void {
    let stays = !steering?.moving && this.target?.seat?.id === this.usedSeat!.id;
    // from the seat itself any way out looks the same, so take the best one
    if (!stays && this.sit.value === 1) {
      if (steering?.moving) this.chooseWayOut(steering, crowd);
      else if (turns.left > 0) {
        this.chooseWayOut(null, crowd);
        // lets whoever comes by pass first
        if (this.heldUp < pace.steadyPlace && this.inTheWay(this.entry!, crowd)) {
          this.heldUp += seconds;
          stays = true;
        } else turns.left -= 1;
      } else stays = true;
    }
    this.sitting = stays;
    this.sit.step(seconds, stays);
    this.travel.step(seconds, 0);
    if (this.sit.value > 0) return;
    this.usedSeat = null;
    this.bound = null;
    this.heldUp = 0;
  }

  // does somebody stand there or come by in a moment
  private inTheWay(at: Point, crowd: readonly Body[]): boolean {
    return crowd.some((one) => {
      if (one === this || one.seatedDown) return false;
      if (!one.walking) return distance(one.heads ?? one, at) < clearBy;
      return one.manners.plan.some(
        (next, index) => times[index]! < soon && distance(next, at) < clearBy,
      );
    });
  }

  private chooseWayOut(steering: Steering | null, crowd: readonly Body[]): void {
    const seat = this.usedSeat!;
    // the long way round the chair only when nothing else is open
    const sides = seat.entries.filter((entry) => !isBehind(seat, entry));
    const entries = sides.length > 0 ? sides : seat.entries;
    let best = -Infinity;
    for (const entry of entries) {
      let worth: number;
      let heading: number;
      if (steering?.moving) {
        worth = steering.towards(entry.x - seat.x, entry.z - seat.z);
        heading = steering.heading;
      } else {
        const goal = this.target;
        if (!goal) break;
        const way = wayTo(entry, goal.seat?.entries[0] ?? goal);
        worth = -way.length - (this.inTheWay(entry, crowd) ? 100 : 0);
        heading = way.at(0).yaw;
      }
      if (worth <= best) continue;
      best = worth;
      this.entry = entry;
      this.startYaw = heading;
    }
    this.travel.anchor(this.entry!.x, this.entry!.z);
  }

  private drive(steering: Steering, seconds: number, crowd: readonly Body[]): void {
    this.moved.x = this.travel.x;
    this.moved.z = this.travel.z;
    steering.step(
      this.moved,
      seconds,
      crowd.filter((one) => one !== this),
    );
    this.travel.place(this.moved.x, this.moved.z, steering.goes.x, steering.goes.z);
    this.bound = null;
  }

  private stepFloor(seconds: number, crowd: readonly Body[], turns: Turns): void {
    const target = this.target;
    if (target && this.bound !== keyOf(target) && turns.left > 0) {
      turns.left -= 1;
      this.head(target, crowd);
    }
    if (this.travel.walking) {
      this.walk(seconds, crowd, turns);
      return;
    }
    this.travel.step(seconds, 0);
    if (target?.seat && this.bound === keyOf(target)) this.sitDown(target.seat, crowd);
  }

  private head(target: Spot, crowd: readonly Body[]): void {
    this.bound = keyOf(target);
    this.manners.newWay();
    if (!target.seat) {
      this.travel.take(wayTo(this.travel, target));
      return;
    }
    let best = Infinity;
    let chosen: Route | null = null;
    for (const entry of target.seat.entries) {
      const way = wayTo(this.travel, entry);
      const taken = crowd.some(
        (one) => one !== this && !one.travel.walking && distance(one, entry) < tooClose,
      );
      const cost =
        way.length + (isBehind(target.seat, entry) ? aroundTheBack : 0) + (taken ? 100 : 0);
      if (cost >= best) continue;
      best = cost;
      chosen = way;
      this.entry = entry;
    }
    this.travel.take(chosen!);
  }

  // somebody stands on the way: takes another one, early
  private goRound(crowd: readonly Body[], turns: Turns): void {
    const { goal, remaining } = this.travel;
    const standing = crowd.filter(
      (one) =>
        one !== this &&
        // of two who wait for each other one has to find another way
        (!one.walking || (one.manners.waited > patience && this.id < one.id)) &&
        !one.seatedDown &&
        distance(one, this) < sees &&
        distance(one, goal) >= nearGoal,
    );
    if (standing.length === 0) return;
    for (let along = 0.3; along < Math.min(sees, remaining); along += 0.25) {
      const at = this.travel.ahead(along);
      if (standing.every((one) => distance(one, at) >= inTheWayOf)) continue;
      this.looked = looksRound;
      turns.left -= 1;
      const way = wayRound(this.travel, goal, standing);
      // rather squeezes past than walks round the whole house
      if (way && way.length < remaining + longestRound) {
        this.travel.take(way);
        this.manners.turnedOff();
      }
      return;
    }
  }

  // starts once nobody else is on the way down there
  private sitDown(seat: Seat, crowd: readonly Body[]): void {
    if (crowd.some((one) => one !== this && one.usedSeat?.id === seat.id)) return;
    this.usedSeat = seat;
    this.startYaw = this.turning.yaw;
  }

  private walk(seconds: number, crowd: readonly Body[], turns: Turns): void {
    const off = wrap(this.travel.heading - this.turning.yaw);
    // turns first, then walks off
    const most = this.topSpeed * clamp(Math.cos(off) + 0.2, 0.08, 1);
    this.looked -= seconds;
    if (this.looked <= 0 && turns.left > 0) this.goRound(crowd, turns);
    this.manners.mind(this, crowd, this.travel, most, seconds);
    const { asideX, asideZ } = this.manners;
    this.travel.step(seconds, this.manners.most, asideX, asideZ);
  }
}
