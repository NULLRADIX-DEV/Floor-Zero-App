import { pace } from '../../motion/pace';
import { pull, settle } from '../../motion/spring';
import { ease } from '../figure/ease';
import { rolled, tipped, type Sole } from '../figure/sole';
import { wrap } from './angle';
import type { Clearance } from './clearance';
import type { Hips, Stand } from './guide';
import { parts, spring, Swing, values, type Values } from './swing';

const { sin, cos, max, abs, hypot } = Math;

const roll = 0.8; // radians the heel comes up behind the body
const mostTwist = 1.4;
const near = 0.06; // metres a foot of the gait may miss its path when it lands

const change = (part: number, way: number) => (part === 2 ? wrap(way) : way);

// a leg follows the hips softly before it is twisted too far
const twisted = (angle: number): number => {
  const free = 1;
  const more = abs(angle) - free;
  if (more <= 0) return angle;
  return Math.sign(angle) * (free + (mostTwist - free) * Math.tanh(more / (mostTwist - free)));
};

// one shoe on the floor of the office, standing on its point or on its way to the next
export class Shoe {
  readonly at: Stand = { x: 0, z: 0, yaw: 0 }; // where it stands
  readonly swing: Swing;
  planted = true;
  led = false; // by the gait
  seated = false; // on its way to the place in front of the seat
  private readonly now = values();
  private readonly path = values();
  private readonly last = values(); // now of the frame before
  private readonly speed = values();
  private readonly shown = values(); // by the pose
  private readonly shownSpeed = values();
  private readonly left = parts.map(spring); // what the path of the gait does not have yet
  private readonly place: Stand = { x: 0, z: 0, yaw: 0 };
  private readonly away = [spring(), spring()] as const; // from the shoe beside it
  private readonly pitch = spring();
  private readonly hover = spring();

  constructor(private readonly scale: number) {
    this.swing = new Swing(scale);
  }

  // where the pose has this shoe in this frame
  show(pose: Values, seconds: number): void {
    for (const part of parts) {
      this.shownSpeed[part] = change(part, pose[part] - this.shown[part]) / seconds;
      this.shown[part] = pose[part];
    }
  }

  // where it stands or will stand
  get ground(): Stand {
    if (this.planted) return this.at;
    if (!this.led) return this.swing.to;
    [this.place.x, this.place.z, this.place.yaw] = this.now;
    return this.place;
  }

  // metres between where it is and where the pose has it
  get off(): number {
    return hypot(this.now[0] - this.shown[0], this.now[1] - this.shown[1]);
  }

  // where the pose has it on the floor
  posed(out: Stand): void {
    [out.x, out.z, out.yaw] = this.shown;
  }

  // metres the pose has it over the floor
  get posedOver(): number {
    return this.shown[3] - tipped(this.shown[4]) * this.scale;
  }

  // on the floor where the pose has it
  stand(): void {
    this.shownSpeed.fill(0);
    for (const part of parts) {
      this.now[part] = this.shown[part];
      this.speed[part] = 0;
    }
    this.land();
  }

  land(): void {
    const [x, z, yaw, height, pitch] = this.now;
    this.planted = true;
    this.at.yaw = yaw;
    this.at.x = x - rolled(pitch) * sin(yaw) * this.scale;
    this.at.z = z - rolled(pitch) * cos(yaw) * this.scale;
    this.pitch.value = pitch;
    this.pitch.speed = this.speed[4];
    this.hover.value = height - tipped(pitch) * this.scale;
    // any faster and it would go into the floor
    this.hover.speed = max(this.speed[3], -pace.soleRate * this.hover.value);
  }

  // from now on the gait leads it, it keeps its place and its speed
  follow(seconds: number): void {
    this.planted = false;
    this.led = true;
    for (const way of this.away) settle(way, 0);
    for (const part of parts) {
      const speed = this.shownSpeed[part];
      this.left[part]!.value = change(part, this.now[part] - this.shown[part]) + speed * seconds;
      this.left[part]!.speed = this.speed[part] - speed;
    }
  }

  // from now on it goes its own way, which starts with its place and its speed
  step(): void {
    this.swing.begin(this.now, this.speed, this.planted);
    this.planted = false;
    this.led = false;
    for (const way of this.away) settle(way, 0);
    for (const part of parts) settle(this.left[part]!, 0);
  }

  // before it moves in this frame
  hold(): void {
    for (const part of parts) this.last[part] = this.now[part];
  }

  // after it has moved in this frame
  measure(seconds: number): void {
    for (const part of parts)
      this.speed[part] = change(part, this.now[part] - this.last[part]) / seconds;
  }

  // in the air: on its path, what is left of the old one dies out
  fly(seconds: number): void {
    if (this.led) for (const part of parts) this.path[part] = this.shown[part];
    else this.swing.at(this.path);
    for (const part of parts) {
      pull(this.left[part]!, 0, pace.stepRate, seconds);
      this.now[part] = this.path[part] + this.left[part]!.value;
    }
    this.now[3] = max(this.now[3], this.lowest);
  }

  // out of the way of the other shoe
  keepOff(clearance: Clearance, hips: Hips, seconds: number): void {
    const { place, now, away } = this;
    [place.x, place.z, place.yaw] = now;
    clearance.keep(place, now[3] - this.lowest);
    // a leg that is stretched already gives no more way
    const free = ease(0.45, 0.3, hypot(now[0] - hips.x, now[1] - hips.z));
    pull(away[0], free * (place.x - now[0]), pace.stepAway, seconds);
    pull(away[1], free * (place.z - now[1]), pace.stepAway, seconds);
    now[0] += away[0].value;
    now[1] += away[1].value;
  }

  // metres of the height at which the tipped sole touches the floor
  private get lowest(): number {
    return tipped(this.now[4]) * this.scale;
  }

  // a foot of the gait is down low and near its path, late in its stance also from higher up
  arrived(part: number): boolean {
    const [x, z] = this.left;
    const low = 0.015 + 0.15 * part;
    return this.now[3] - this.lowest < low && hypot(x!.value, z!.value) < near;
  }

  // on its point, only the heel comes up when the body has gone ahead
  rest(seconds: number, hips: Hips, sits: boolean): void {
    const { at, now } = this;
    const behind = (hips.x - at.x) * sin(hips.yaw) + (hips.z - at.z) * cos(hips.yaw);
    pull(this.pitch, sits ? 0 : roll * ease(0.05, 0.5, behind), pace.heelRate, seconds);
    pull(this.hover, 0, pace.soleRate, seconds);
    const pitch = this.pitch.value;
    now[0] = at.x + rolled(pitch) * sin(at.yaw) * this.scale;
    now[1] = at.z + rolled(pitch) * cos(at.yaw) * this.scale;
    now[2] = hips.yaw + twisted(wrap(at.yaw - hips.yaw));
    now[3] = tipped(pitch) * this.scale + this.hover.value;
    now[4] = pitch;
  }

  // its sole as the figure sees it
  into(out: Sole, hips: Hips): void {
    const x = (this.now[0] - hips.x) / this.scale;
    const z = (this.now[1] - hips.z) / this.scale;
    out.x = x * cos(hips.yaw) - z * sin(hips.yaw);
    out.z = x * sin(hips.yaw) + z * cos(hips.yaw);
    out.y = (this.now[3] - hips.y) / this.scale;
    out.yaw = wrap(this.now[2] - hips.yaw);
    out.pitch = this.now[4];
  }
}
