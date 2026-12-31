import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { poseSize, type PoseOf } from './pose';
import type { Pose, PoseId } from './poseId';
import { poses } from './poses';
import { fromStart } from './poses/feeling';

const nudge = 1e-4; // seconds, to read how fast a pose moves

export class Blend {
  readonly pose: Pose = new Float32Array(poseSize);
  private name: PoseId;
  private source: PoseOf;
  private wanted: PoseOf;
  private followed = false;
  private wantsFollowed = false;
  private again = false;
  private started = 0;
  // what is left of the earlier poses, dies out with momentum
  private readonly left: Spring[] = Array.from({ length: poseSize }, () => ({
    value: 0,
    speed: 0,
  }));
  private readonly target = new Float32Array(poseSize);
  private readonly last = new Float32Array(poseSize); // the target of the frame before
  private lastSeconds = 1;
  private readonly before = new Float32Array(poseSize);
  private readonly after = new Float32Array(poseSize);

  constructor(
    first: PoseId,
    private readonly seed: number,
  ) {
    this.name = first;
    this.source = this.wanted = poses[first];
    this.sample(this.source, 0, this.target);
    this.last.set(this.target);
    this.pose.set(this.target);
  }

  get shown(): PoseId {
    return this.name;
  }

  // again: starts the same pose anew, a second cheer
  change(to: PoseId, again = false): void {
    this.name = to;
    this.wanted = poses[to];
    this.wantsFollowed = false;
    this.again ||= again;
  }

  // a pose that no name stands for, like the one of a walk, counts as standing
  follow(source: PoseOf): void {
    this.name = 'stand';
    this.wanted = source;
    this.wantsFollowed = true;
  }

  step(time: number, seconds: number): void {
    if (this.wanted !== this.source || this.again) this.takeOver(time - seconds);
    this.last.set(this.target);
    this.lastSeconds = seconds;
    this.sample(this.source, time, this.target);
    for (let joint = 0; joint < poseSize; joint += 1) {
      const spring = this.left[joint]!;
      pull(spring, 0, pace.poseRate, seconds);
      this.pose[joint] = this.target[joint]! + spring.value;
    }
  }

  settle(time: number): void {
    this.source = this.wanted;
    this.followed = this.wantsFollowed;
    this.again = false;
    this.started = time;
    for (const spring of this.left) settle(spring, 0);
    this.sample(this.source, time, this.target);
    this.last.set(this.target);
    this.pose.set(this.target);
  }

  private sample(source: PoseOf, time: number, out: Pose): void {
    source(out, fromStart.has(source) ? time - this.started : time, this.seed);
  }

  // keeps place and speed: whatever the new pose does not have yet goes into the springs
  private takeOver(time: number): void {
    // a followed source may have moved on already, so its own frames tell where it was
    if (this.followed) this.add(this.target, this.last, this.lastSeconds, this.target, 1);
    else this.remember(time, 1);
    this.source = this.wanted;
    this.followed = this.wantsFollowed;
    this.again = false;
    this.started = time;
    this.remember(time, -1);
    this.sample(this.source, time, this.target);
  }

  private remember(time: number, sign: number): void {
    this.sample(this.source, time - nudge, this.before);
    this.sample(this.source, time + nudge, this.after);
    this.sample(this.source, time, this.target);
    this.add(this.after, this.before, 2 * nudge, this.target, sign);
  }

  private add(later: Pose, earlier: Pose, between: number, place: Pose, sign: number): void {
    for (let joint = 0; joint < poseSize; joint += 1) {
      const spring = this.left[joint]!;
      spring.value += sign * place[joint]!;
      spring.speed += (sign * (later[joint]! - earlier[joint]!)) / between;
    }
  }
}
