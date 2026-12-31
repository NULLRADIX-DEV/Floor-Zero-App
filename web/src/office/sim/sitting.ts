import { pace } from '../../motion/pace';
import { ease } from '../figure/ease';
import { local } from '../floor/local';
import type { Point, Seat } from '../floor/shapes';
import { wrap } from './angle';

export interface Placed {
  x: number;
  z: number;
  yaw: number;
}

export const rollBack = 0.35; // how far the chair gives way
const sittingChair = -0.03; // chair behind the seat point
const footing = 0.13; // where the feet stand in front of the chair
const sofaFooting = 0.5;

const ramp = 0.25;

// 0 to 1 with a short start and stop and an even pace between them
function glide(part: number): number {
  const at = Math.min(1, Math.max(0, part));
  const edge = Math.min(at, 1 - at);
  const run = edge < ramp ? edge ** 2 / (2 * ramp) : edge - ramp / 2;
  return (at < 0.5 ? run : 1 - ramp - run) / (1 - ramp);
}

// what happens when, as parts of the whole way down
const stepped = (value: number) => glide(value / 0.64);
export const hipsDown = (value: number): number => ease(0.42, 0.82, value);
export const elbowsUp = (value: number): number => ease(0.52, 0.9, value);
export const armsUp = (value: number): number => ease(0.55, 1, value);
const rolledBack = (value: number) => ease(0, 0.22, value);
const rolledIn = (value: number) => ease(0.7, 0.98, value);
const turned = (value: number) => ease(0.05, 0.62, value);

const bezier = (a: number, b: number, c: number, d: number, part: number): number => {
  const rest = 1 - part;
  return rest ** 3 * a + 3 * rest ** 2 * part * b + 3 * rest * part ** 2 * c + part ** 3 * d;
};

const acrossOf = (seat: Seat, point: Point) =>
  (point.x - seat.x) * Math.cos(seat.yaw) - (point.z - seat.z) * Math.sin(seat.yaw);

const alongOf = (seat: Seat, point: Point) =>
  (point.x - seat.x) * Math.sin(seat.yaw) + (point.z - seat.z) * Math.cos(seat.yaw);

export const isBehind = (seat: Seat, entry: Point): boolean =>
  Math.abs(acrossOf(seat, entry)) < 0.3 && alongOf(seat, entry) < 0;

// from the entry round the chair to where the feet stand
function stepIn(out: Point, seat: Seat, entry: Point, part: number): void {
  const across = acrossOf(seat, entry);
  const along = alongOf(seat, entry);
  const front = seat.chair ? footing : sofaFooting;
  const behind = isBehind(seat, entry);
  const side = behind ? 0.58 : across;
  const first = !seat.chair
    ? [(across * 2) / 3, along + (front - along) / 3]
    : behind
      ? [side, along + 0.1]
      : [side * 0.8, 0.02];
  const second = !seat.chair
    ? [across / 3, along + ((front - along) * 2) / 3]
    : behind
      ? [side, 0.12]
      : [side * 0.4, 0.12];
  const point = local(
    seat,
    bezier(across, first[0]!, second[0]!, 0, part),
    bezier(along, first[1]!, second[1]!, front, part),
  );
  out.x = point.x;
  out.z = point.z;
}

// the middle between the feet while they step round the chair
export const feetAt = (out: Point, seat: Seat, entry: Point, value: number): void =>
  stepIn(out, seat, entry, stepped(value));

// where the figure stands or sits at this part of the way down
export function pathAt(out: Point, seat: Seat, entry: Point, value: number): void {
  if (value === 1) {
    out.x = seat.x;
    out.z = seat.z;
    return;
  }
  stepIn(out, seat, entry, stepped(value));
  const down = hipsDown(value);
  if (down === 0) return;
  const behind = seat.chair ? rollBack * (1 - rolledIn(value)) : 0;
  out.x += (seat.x - Math.sin(seat.yaw) * behind - out.x) * down;
  out.z += (seat.z - Math.cos(seat.yaw) * behind - out.z) * down;
}

export const headingAt = (seat: Seat, from: number, value: number): number =>
  from + wrap(seat.yaw - from) * turned(value);

// rest: where the chair stands when nobody uses it
export function chairAt(out: Placed, seat: Seat, rest: Readonly<Placed>, value: number): void {
  const drawn = rolledBack(value);
  const sin = Math.sin(seat.yaw);
  const cos = Math.cos(seat.yaw);
  const back = rollBack * (drawn - rolledIn(value));
  out.x = rest.x + (seat.x + sin * sittingChair - rest.x) * drawn - sin * back;
  out.z = rest.z + (seat.z + cos * sittingChair - rest.z) * drawn - cos * back;
  out.yaw = rest.yaw + wrap(seat.yaw - rest.yaw) * drawn;
}

// 0 stands, 1 sits, turns round from anywhere without a jolt
export class SitValue {
  value = 0;
  private rate = 0;
  private rises = false; // from the seat itself, not back from half way down

  // how fast it gets to its pace
  private get gain(): number {
    return this.rises ? pace.riseRate : pace.poseRate;
  }

  step(seconds: number, sitting: boolean): void {
    this.rises = !sitting && (this.rises || this.value === 1);
    const wanted = (sitting ? 1 : -1) / pace.sit;
    this.rate += (wanted - this.rate) * (1 - Math.exp(-this.gain * seconds));
    this.value += this.rate * seconds;
    if (this.value > 0 && this.value < 1) return;
    this.value = this.value > 0 ? 1 : 0;
    this.rate = 0;
  }

  after(seconds: number, sitting: boolean): number {
    const wanted = (sitting ? 1 : -1) / pace.sit;
    const lag = (1 - Math.exp(-this.gain * seconds)) / this.gain;
    const value = this.value + wanted * seconds + (this.rate - wanted) * lag;
    return Math.min(1, Math.max(0, value));
  }

  set(value: 0 | 1): void {
    this.value = value;
    this.rate = 0;
  }
}
