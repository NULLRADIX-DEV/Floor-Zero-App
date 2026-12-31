import { pace } from '../../motion/pace';
import { pull, type Spring } from '../../motion/spring';
import { glide } from '../../motion/timing';
import { ease } from './ease';
import { gaitPose, runShare, strideAt } from './gait';
import { Gather } from './gather';
import { footOf, kneeOf, liftFoot, thighOf, type Foot, type Side } from './legs';
import { Joint, poseSize, type PoseOf } from './pose';
import { lowestSole } from './sole';
import type { Pose } from './poseId';
import { stand } from './poses/place';

const { PI, min, max } = Math;

const creeping = 0.02; // metres per second that count as standing
const shortest = 0.45; // of a full step, when slow
const lastSteps = 1.2; // metres before the goal in which the stride shrinks to nothing
const runAfter = 0.6; // metres to change between walking and running
const onset = 3 / pace.poseRate; // seconds from the legs as they are into the gait
const onsetLift = 0.3; // radians that lift the first swinging foot
const shortLift = 0.55; // radians that lift a foot whose step is short
const sides = [0, 1] as const;
const legJoints = [...thighOf, ...kneeOf, Joint.height];

type Mode = 'stands' | 'walks' | 'gathers';

const part = (phase: number, leg: Side) => (((phase / (2 * PI) + leg * 0.5) % 1) + 1) % 1;

// the walking of one figure: step it in every frame with the speed of its body, 0 when it stands
export class Walk {
  private mode: Mode = 'stands';
  private phase = 0;
  private run = 0;
  private age = 0; // since it set off
  private readonly weight: Spring = { value: 0, speed: 0 };
  private readonly reach: Spring = { value: 1, speed: 0 }; // of the stride, 0 at the goal
  private readonly length = [1, 1]; // of its step, 1 is full
  private readonly foot: Foot = { z: 0, y: 0 };
  private readonly still = new Float32Array(poseSize);
  private readonly gait = new Float32Array(poseSize);
  private readonly from = new Float32Array(poseSize); // the pose it set off from
  private readonly current: Pose = new Float32Array(poseSize);
  private readonly before = new Float32Array(poseSize);
  private readonly rate = new Float32Array(poseSize);
  private readonly gathering: Gather;

  constructor(private readonly seed: number) {
    stand(this.still, 0, seed);
    this.gait.set(this.still);
    this.current.set(this.still);
    this.gathering = new Gather(this.still);
  }

  // feet together and at rest, a named pose can take over
  get standing(): boolean {
    return this.mode === 'stands' && this.weight.value < 0.01;
  }

  // in the steady part of a way, where the legs of the gait can be trusted
  get striding(): boolean {
    return this.mode === 'walks';
  }

  // where this leg is in the gait, below a half its foot is on the floor
  partOf(leg: Side): number {
    return part(this.phase, leg);
  }

  readonly pose: PoseOf = (out) => out.set(this.current);

  // left: metres to where the body will stand, null when nobody knows
  step(speed: number, seconds: number, left: number | null = null): void {
    this.before.set(this.current);
    const reach = left === null ? 1 : ease(0, lastSteps, left);
    pull(this.reach, reach, pace.poseRate, seconds);
    if (speed > creeping) this.stride(speed, seconds, left);
    else if (this.mode === 'walks') this.halt();
    pull(this.weight, min(1, speed / pace.walk), pace.poseRate, seconds);
    const share = this.weight.value;
    for (let joint = 0; joint < poseSize; joint += 1)
      this.current[joint] = this.still[joint]! + (this.gait[joint]! - this.still[joint]!) * share;

    if (this.mode === 'walks') this.onGait();
    else if (this.mode === 'gathers') {
      this.gathering.step(this.current, seconds);
      if (this.gathering.done) this.mode = 'stands';
    } else for (const joint of legJoints) this.current[joint] = this.before[joint]!;

    for (let joint = 0; joint < poseSize; joint += 1)
      this.rate[joint] = (this.current[joint]! - this.before[joint]!) / seconds;
  }

  private stride(speed: number, seconds: number, left: number | null): void {
    const slow = min(1, max(shortest, speed / pace.walk));
    if (this.mode !== 'walks') this.setOff(slow);
    const way = speed * seconds;
    this.age += seconds;
    // the last steps are walked
    const run = left !== null && left < lastSteps ? 0 : runShare(speed);
    this.run += (run - this.run) * min(1, way / runAfter);

    const planted = part(this.phase, 0) < 0.5 ? 0 : 1;
    const full = this.length[planted]! * this.reach.value;
    const phase = this.phase + (way * strideAt(this.run)) / max(shortest, full);
    for (const leg of sides) this.swing(leg, part(this.phase, leg), part(phase, leg), slow);
    this.phase = phase;
    gaitPose(this.gait, phase, this.run, this.seed);
  }

  // only a foot in the air changes the length of its step, and has it when it lands
  private swing(leg: Side, was: number, now: number, wanted: number): void {
    if (now < 0.5) return;
    const from = max(0, was - 0.5) * 2;
    const share = max(0, ((now - 0.5) * 2 - from) / (1 - from));
    this.length[leg] = this.length[leg]! + (wanted - this.length[leg]!) * share;
  }

  // the gait begins at the moment that fits the front foot, which stays on the floor
  private setOff(length: number): void {
    footOf(this.current, 0, this.foot);
    const left = this.foot.z;
    footOf(this.current, 1, this.foot);
    const planted: Side = this.foot.z > left + 0.01 ? 1 : 0;
    const front = max(left, this.foot.z);

    this.mode = 'walks';
    this.run = 0;
    this.age = 0;
    this.from.set(this.current);
    this.length[0] = this.length[1] = length;
    let low = 0.08;
    let high = 0.4;
    for (let again = 0; again < 8; again += 1) {
      const middle = (low + high) / 2;
      gaitPose(this.gait, 2 * PI * middle, 0, this.seed);
      footOf(this.gait, 0, this.foot);
      if (this.foot.z * length > front) low = middle;
      else high = middle;
    }
    this.phase = 2 * PI * (low + planted * 0.5);
  }

  private halt(): void {
    this.mode = 'gathers';
    const swinging = part(this.phase, 0) >= 0.5 ? 0 : 1;
    this.gathering.begin(this.current, this.rate, swinging);
  }

  // the legs of the gait, smaller for short steps and near the goal
  private onGait(): void {
    const out = this.current;
    const reach = this.reach.value;
    for (const leg of sides) {
      out[thighOf[leg]] = this.scaled(thighOf[leg], this.length[leg]! * reach);
      out[kneeOf[leg]] = max(0, this.scaled(kneeOf[leg], this.length[leg]! * reach));
      this.clear(out, leg);
    }
    const length = (this.length[0]! + this.length[1]!) / 2;
    out[Joint.height] = this.scaled(Joint.height, length * reach);
    const time = min(1, this.age / onset);
    if (time < 1) this.lead(out, part(this.phase, 0) >= 0.5 ? 0 : 1, time);
    out[Joint.height]! -= min(0, lowestSole(out));
  }

  // out of the legs as they are: the one that swings leaves the floor before it travels
  private lead(out: Pose, swinging: Side, time: number): void {
    const travel = glide(max(0, time - 0.2) / 0.8);
    for (let joint = 0; joint < poseSize; joint += 1) {
      const swings = joint === thighOf[swinging] || joint === kneeOf[swinging];
      const into = swings ? travel : glide(time);
      out[joint] = this.from[joint]! + (out[joint]! - this.from[joint]!) * into;
    }
    liftFoot(out, swinging, onsetLift * glide(min(1, time / 0.4)) * (1 - travel));
  }

  // short steps need help to get the swinging foot over the floor
  private clear(out: Pose, leg: Side): void {
    const at = part(this.phase, leg);
    if (at < 0.5) return;
    liftFoot(out, leg, shortLift * (1 - this.length[leg]!) * Math.sin(2 * PI * at) ** 2);
  }

  private scaled(joint: number, part: number): number {
    return this.still[joint]! + (this.gait[joint]! - this.still[joint]!) * part;
  }
}
