import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import type { Side } from '../figure/legs';
import { Joint, poseSize } from '../figure/pose';
import type { Pose } from '../figure/poseId';
import { lack, reachSole, softlyTipped, soleAt, soleOf } from '../figure/sole';
import { wrap } from './angle';
import { Footfall, other, outwards } from './footfall';
import type { Guide, Hips, Stand } from './guide';
import { Shoe } from './shoe';
import { values } from './swing';

const { sin, cos, max, exp, log, hypot, tanh } = Math;

const sides = [0, 1] as const;
const clearance = 0.03; // metres a foot of the gait keeps over the floor
const soft = 0.018; // metres over which the pelvis starts to give in
const deepest = 0.12; // metres the pelvis comes down at most for a leg
const farthest = 0.58; // metres from the hips at which a shoe is pulled off the floor
const straight = 0.45; // radians off its way at which the gait may lead the feet
const astray = 0.7; // and at which it does no longer
const turnedAway = 0.8; // radians between the hips and a shoe the gait still walks over
const leaves = 0.3; // part of the gait from which a standing foot is about to lift anyhow
const beside = 0.03; // metres such a shoe stands on its side at least
const fitting = 0.12; // metres between the gait and the shoes
const legs = [
  Joint.height,
  Joint.thighLeft,
  Joint.kneeLeft,
  Joint.thighRight,
  Joint.kneeRight,
  Joint.legSpread,
  Joint.legsAside,
  Joint.twistLeft,
  Joint.twistRight,
  Joint.ankleLeft,
  Joint.ankleRight,
  Joint.ankleLeftTurn,
  Joint.ankleRightTurn,
  Joint.ankleLeftRoll,
  Joint.ankleRightRoll,
];

// keeps the shoes of one person on the floor: a shoe that stands stays on its point
export class Feet {
  private readonly shoes: readonly [Shoe, Shoe];
  private readonly footfall: Footfall;
  private readonly own: Spring = { value: 0, speed: 0 }; // share of the legs, 0 leaves the pose
  private gait = false;
  private stood = 0; // seconds in the pose of the place
  private latest: Side | null = null; // that stepped
  private readonly sole = soleAt();
  private readonly soon: Stand = { x: 0, z: 0, yaw: 0 }; // the hips in a moment
  private readonly solved: Pose = new Float32Array(poseSize);
  private readonly seen = values();

  constructor(private readonly scale: number) {
    this.shoes = [new Shoe(scale), new Shoe(scale)];
    this.footfall = new Footfall(this.shoes, scale);
  }

  get stepping(): boolean {
    return this.shoes.some((shoe) => !shoe.planted);
  }

  // the only one in the air
  get swinging(): Side | null {
    const [left, right] = this.shoes;
    return left.planted === right.planted ? null : left.planted ? 1 : 0;
  }

  carries(leg: Side): boolean {
    return this.shoes[leg].planted;
  }

  settle(): void {
    settle(this.own, 0);
    this.gait = false;
    for (const shoe of this.shoes) shoe.planted = true;
  }

  step(seconds: number, hips: Hips, pose: Pose, guide: Guide): void {
    const rests = this.own.value < 0.002;
    if (rests && !guide.busy) {
      this.latest = null;
      return;
    }
    for (const leg of sides) {
      this.see(pose, hips, leg, seconds, guide);
      if (this.shoes[leg].planted) this.shoes[leg].seated = guide.seat !== null;
    }
    if (rests) for (const shoe of this.shoes) shoe.stand();
    this.stood = guide.stands ? this.stood + seconds : 0;
    const works = this.works(guide);
    pull(this.own, works ? 1 : 0, works ? pace.feetOn : pace.feetOff, seconds);
    this.choose(guide, hips);
    for (const leg of sides) this.move(leg, seconds, hips, guide);
    if (!this.gait && !this.stepping) {
      const next = this.next(guide);
      if (next !== null) this.setOff(next, guide);
    }
    this.write(pose, hips);
  }

  // until both shoes stand where the pose of the place wants them
  private works(guide: Guide): boolean {
    if (guide.busy) return true;
    if (this.own.value < 0.5) return false;
    return this.stepping || guide.gathers || this.next(guide) !== null;
  }

  private next(guide: Guide): Side | null {
    return this.stood > pace.placing ? null : this.footfall.next(guide, this.latest);
  }

  // the gait leads once its feet are where the shoes are, and lets go when both are down
  private choose(guide: Guide, hips: Hips): void {
    if (this.gait) {
      this.gait =
        guide.walks &&
        guide.astray < astray &&
        (guide.strides || this.stepping) &&
        !this.isAside(hips, guide);
      return;
    }
    if (!guide.strides || guide.astray > straight || this.isAside(hips, guide)) return;
    this.gait = guide.speed > pace.stroll + 0.2 || sides.every((leg) => this.fits(leg, guide));
  }

  // a standing shoe the body has turned away from or moved over needs a step of its own
  private isAside({ x, z, yaw }: Hips, guide: Guide): boolean {
    return sides.some((leg) => {
      const { planted, at } = this.shoes[leg];
      if (!planted || guide.part(leg) > leaves) return false;
      const aside = (at.x - x) * cos(yaw) - (at.z - z) * sin(yaw);
      return Math.abs(wrap(at.yaw - yaw)) > turnedAway || outwards(leg) * aside < beside;
    });
  }

  private fits(leg: Side, guide: Guide): boolean {
    const { planted, off } = this.shoes[leg];
    return planted === guide.part(leg) < 0.5 && off < fitting;
  }

  // the shoes of the pose on the floor of the office
  private see(pose: Pose, hips: Hips, leg: Side, seconds: number, guide: Guide): void {
    soleOf(pose, leg, this.sole);
    const { x, y, z, yaw, pitch } = this.sole;
    const out = this.seen;
    out[0] = hips.x + (x * cos(hips.yaw) + z * sin(hips.yaw)) * this.scale;
    out[1] = hips.z + (z * cos(hips.yaw) - x * sin(hips.yaw)) * this.scale;
    out[2] = hips.yaw + yaw;
    out[3] = hips.y + y * this.scale;
    out[4] = pitch;
    const part = guide.part(leg);
    if (guide.walks && part > 0.5) {
      const over = clearance * sin(2 * Math.PI * part) ** 2;
      out[3] = max(out[3], softlyTipped(pitch) * this.scale + over);
    }
    this.shoes[leg].show(out, seconds);
  }

  // on its own way
  private setOff(leg: Side, guide: Guide): void {
    this.latest = leg;
    this.shoes[leg].step();
    this.footfall.lead(leg, guide, 0);
  }

  private move(leg: Side, seconds: number, hips: Hips, guide: Guide): void {
    const shoe = this.shoes[leg];
    shoe.hold();
    const part = guide.part(leg);
    const bears = this.bears(leg, part);
    const lost = shoe.planted && guide.walks && this.isLost(shoe, guide);
    if (!this.gait) {
      if (lost || (!shoe.planted && shoe.led)) this.setOff(leg, guide);
    } else if (shoe.planted ? lost || (!bears && guide.strides) : !shoe.led) {
      this.latest = leg;
      shoe.follow(seconds);
    }

    if (shoe.planted) shoe.rest(seconds, hips, guide.seat !== null);
    else {
      if (!shoe.led) this.footfall.lead(leg, guide, seconds);
      shoe.fly(seconds);
      this.footfall.keepApart(leg, hips, seconds);
      if (shoe.led ? bears && shoe.arrived(part) : shoe.swing.gone === 1) shoe.land();
    }
    shoe.measure(seconds);
  }

  // on its own a foot looks ahead, or its leg is stretched before it leaves the floor
  private isLost({ at }: Shoe, guide: Guide): boolean {
    const { soon } = this;
    guide.after(this.gait ? 0 : pace.stepAhead, soon, false);
    return hypot(at.x - soon.x, at.z - soon.z) > farthest;
  }

  // a runner takes his foot off the floor long before the other one lands, a walker never
  private bears(leg: Side, part: number): boolean {
    const alone = !this.shoes[other(leg)].planted;
    const over = this.shoes[leg].posedOver;
    return part < 0.2 || (alone ? part < 0.6 && over < 0.03 : part < 0.5 && over < 0.015);
  }

  private write(pose: Pose, hips: Hips): void {
    const { solved } = this;
    solved.set(pose);
    let sum = 1;
    for (const leg of sides) {
      this.shoes[leg].into(this.sole, hips);
      sum += exp(lack(solved, leg, this.sole) / soft);
    }
    solved[Joint.height]! -= deepest * tanh((soft * log(sum)) / deepest);
    for (const leg of sides) {
      this.shoes[leg].into(this.sole, hips);
      reachSole(solved, leg, this.sole);
    }
    const share = this.own.value;
    for (const joint of legs) pose[joint]! += (solved[joint]! - pose[joint]!) * share;
  }
}
