import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { Blend } from '../figure/blend';
import { ease } from '../figure/ease';
import type { Side } from '../figure/legs';
import { Joint, poseSize, type PoseOf } from '../figure/pose';
import type { Pose, PoseId } from '../figure/poseId';
import { poses } from '../figure/poses';
import { Walk } from '../figure/walk';
import { keepAbove } from './footing';
import { armsUp, elbowsUp, hipsDown } from './sitting';

const turnReach = 0.12; // metres the feet cover per radian of turning
const reachingLean = 0.45; // the upper body leans forward on the way down

const arms: readonly number[] = [
  Joint.armLeftPitch,
  Joint.armLeftRoll,
  Joint.armLeftTwist,
  Joint.armRightPitch,
  Joint.armRightRoll,
  Joint.armRightTwist,
];
const elbows: readonly number[] = [Joint.elbowLeft, Joint.elbowRight];
const legs: readonly number[] = [
  Joint.height,
  Joint.thighLeft,
  Joint.kneeLeft,
  Joint.thighRight,
  Joint.kneeRight,
  Joint.hipRoll,
  Joint.legSpread,
];

const seatedForm: Partial<Record<PoseId, PoseId>> = {
  cheer: 'cheerSeated',
  slumpStanding: 'slump',
};

const mix = (from: number, to: number, part: number) => from + (to - from) * part;
const zero = (): Spring => ({ value: 0, speed: 0 });

// the two of a paired spot swing against each other, whoever they are
const sided = new Map<string, PoseOf>();
function sidedPose(id: PoseId, side: number): PoseOf {
  const key = `${id}:${side}`;
  let pose = sided.get(key);
  if (!pose) {
    pose = (out, time) => poses[id](out, time, side);
    sided.set(key, pose);
  }
  return pose;
}

// the pose of one person: on foot, on the seat, and a feeling over both
export class Posture {
  readonly pose: Pose = new Float32Array(poseSize);
  standing: PoseId = 'stand';
  side: number | null = null; // which of a paired spot
  seated: PoseId = 'rest';
  sit = 0;
  glance: number | null = null; // head turn towards somebody
  feeling = false;
  private readonly base: Pose = new Float32Array(poseSize); // the legs below a feeling
  private readonly foot: Blend;
  private readonly chair: Blend;
  private readonly felt: Blend;
  private feltId: PoseId = 'stand';
  private readonly weight = zero();
  private readonly free = zero(); // how much the feeling may take the legs
  private readonly looking = zero();
  private readonly glanced = zero();
  private walk: Walk;
  private readonly covered = zero(); // speed of the feet
  private readonly turning = zero(); // what turning adds to it
  private now = 0;

  constructor(private readonly seed: number) {
    this.walk = new Walk(seed);
    this.foot = new Blend('stand', seed);
    this.chair = new Blend('rest', seed);
    this.felt = new Blend('stand', seed);
  }

  get striding(): boolean {
    return this.walk.striding;
  }

  // the legs are in the pose of the place, no step of the walk is left over
  get stands(): boolean {
    return this.walk.standing;
  }

  partOf(leg: Side): number {
    return this.walk.partOf(leg);
  }

  get seatPose(): Pose {
    return this.chair.pose;
  }

  // anew: starts over, also when it is the same feeling again
  feel(feeling: PoseId, anew: boolean): void {
    this.feltId = feeling;
    this.felt.change(feeling, anew);
    if (this.weight.value < 0.01) this.felt.settle(this.now);
  }

  // moved in metres per second, turned in radians per second, floor: the height of the figure,
  // left: metres to where the way or the coasting ends, null when nobody knows
  step(
    time: number,
    seconds: number,
    moved: number,
    turned: number,
    floor: number,
    left: number | null = null,
  ): void {
    this.cover(seconds, moved, turned * turnReach, left !== null);
    const speed = this.covered.value < pace.shuffle ? 0 : this.covered.value;
    this.walk.step(speed, seconds, left);
    this.now = time;

    if (this.sit < 1) {
      if (this.walk.standing) this.stand();
      else this.foot.follow(this.walk.pose);
      this.foot.step(time, seconds);
    } else {
      this.stand();
      this.foot.settle(time);
    }
    this.chair.change(this.seated);
    if (this.sit > 0) this.chair.step(time, seconds);
    else this.chair.settle(time);

    this.lay(seconds);
    this.feelOver(time, seconds);
    // the feet of the gait are its own business
    keepAbove(this.pose, -floor, ease(0.2, 0.42, this.sit));
  }

  // turning is stepped on a way only, whoever has arrived just turns
  private cover(seconds: number, moved: number, turned: number, onWay: boolean): void {
    pull(this.turning, onWay ? turned : 0, pace.turnRate, seconds);
    // the few steps at a chair are walked, however quick the way down is
    const most = this.sit > 0 ? pace.walk : pace.run;
    if (!onWay) {
      pull(this.covered, Math.min(most, moved), pace.turnRate, seconds);
      return;
    }
    // a body that stops or starts dead does not do that to the legs
    const wanted = Math.max(
      moved,
      this.turning.value,
      this.covered.value - pace.slowDown * seconds,
    );
    this.covered.value = Math.min(
      pace.run,
      wanted,
      this.covered.value + 2 * pace.speedUp * seconds,
    );
    this.covered.speed = 0;
  }

  settle(time: number, sit: number): void {
    this.sit = sit;
    this.now = time;
    settle(this.covered, 0);
    settle(this.turning, 0);
    this.walk = new Walk(this.seed); // no half step is left over
    this.stand();
    this.foot.settle(time);
    this.chair.change(this.seated);
    this.chair.settle(time);
    settle(this.weight, 0);
    settle(this.looking, this.glance === null ? 0 : 1);
    settle(this.glanced, this.glance ?? 0);
    this.lay(0);
  }

  private stand(): void {
    if (this.side === null) this.foot.change(this.standing);
    else this.foot.follow(sidedPose(this.standing, this.side));
  }

  private lay(seconds: number): void {
    const low = hipsDown(this.sit);
    const elbow = elbowsUp(this.sit);
    const arm = armsUp(this.sit);
    const from = this.foot.pose;
    const to = this.chair.pose;
    const out = this.pose;
    for (let joint = 0; joint < poseSize; joint += 1)
      out[joint] = mix(from[joint]!, to[joint]!, low);
    for (const joint of arms) out[joint] = mix(from[joint]!, to[joint]!, arm);
    for (const joint of elbows) out[joint] = mix(from[joint]!, to[joint]!, elbow);
    const bulge = 4 * low * (1 - low);
    out[Joint.lean]! += reachingLean * bulge;
    out[Joint.headPitch]! -= 0.25 * bulge;

    pull(this.looking, this.glance === null ? 0 : 1, pace.turnRate, seconds);
    pull(this.glanced, this.glance ?? this.glanced.value, pace.turnRate, seconds);
    out[Joint.headTurn] = mix(out[Joint.headTurn]!, this.glanced.value, this.looking.value);
  }

  private feelOver(time: number, seconds: number): void {
    pull(this.weight, this.feeling ? 1 : 0, pace.turnRate, seconds);
    const rests = this.sit === 0 && this.walk.standing;
    pull(this.free, rests ? 1 : 0, pace.turnRate, seconds);
    if (!this.feeling && this.weight.value < 0.001) {
      settle(this.weight, 0);
      return;
    }
    const sat = seatedForm[this.feltId];
    if (sat && this.sit > 0.5) this.feel(sat, false);
    this.base.set(this.pose);
    this.felt.step(time, seconds);
    const all = this.weight.value;
    for (let joint = 0; joint < poseSize; joint += 1)
      this.pose[joint] = mix(this.pose[joint]!, this.felt.pose[joint]!, all);
    const kept = all * (1 - this.free.value);
    if (kept === 0) return;
    // the legs stay with what the body does
    for (const joint of legs)
      this.pose[joint]! += (this.base[joint]! - this.felt.pose[joint]!) * kept;
  }
}
