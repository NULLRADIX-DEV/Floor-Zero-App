import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { footOf, kneeOf, liftFoot, lowestCorner, reachFoot, thighOf, type Foot } from './legs';
import { Joint, poseSize } from './pose';
import type { Pose } from './poseId';

const { abs, min, max } = Math;
const sides = [0, 1] as const;

const settleRate = 1.4 * pace.poseRate;
const liftLead = 1.3 / pace.poseRate; // seconds a standing foot lifts before it travels
const lift = 0.7;
const clearOfFloor = 0.03; // metres
const nearly = 0.04; // radians, close enough for the other leg to start
const beside = 0.07; // metres, feet that need no lifting

type Side = 0 | 1;

interface Leg {
  thigh: Spring;
  knee: Spring;
  up: Spring; // how far off the floor
}

const spring = (): Spring => ({ value: 0, speed: 0 });
const leg = (): Leg => ({ thigh: spring(), knee: spring(), up: spring() });
const other = (side: Side): Side => (side === 0 ? 1 : 0);

// ends a walk: one foot is put beside the other, then the other one is put in order
export class Gather {
  private readonly legs: readonly [Leg, Leg] = [leg(), leg()];
  private moving: Side = 0;
  private turn = 0; // 0 the first foot, 1 the other, 2 done
  private since = 0;
  private grounded = true;
  private together = false;
  private height = 0;
  private readonly foot: Foot = { z: 0, y: 0 };
  private readonly goal = new Float32Array(poseSize);

  constructor(private readonly still: Pose) {}

  get done(): boolean {
    return this.turn === 2;
  }

  // a swinging foot that is off the floor keeps its momentum, the other one stops
  begin(pose: Pose, rate: Pose, swinging: Side): void {
    const airborne = this.corner(pose, swinging) > clearOfFloor ? swinging : null;
    for (const side of sides) {
      const { thigh, knee, up } = this.legs[side];
      thigh.value = pose[thighOf[side]]!;
      knee.value = pose[kneeOf[side]]!;
      thigh.speed = side === airborne ? rate[thighOf[side]]! : 0;
      knee.speed = side === airborne ? rate[kneeOf[side]]! : 0;
      settle(up, 0);
    }
    this.height = pose[Joint.height]!;
    footOf(pose, 0, this.foot);
    const first = abs(this.foot.z);
    footOf(pose, 1, this.foot);
    this.start(airborne ?? (first > abs(this.foot.z) ? 0 : 1), airborne === null);
    // feet that are together already only need their knees straightened
    this.together = max(first, abs(this.foot.z)) < beside;
    // feet that are together may go on, none of them can slide far
    if (this.together)
      for (const side of sides) {
        this.legs[side].thigh.speed = rate[thighOf[side]]!;
        this.legs[side].knee.speed = rate[kneeOf[side]]!;
      }
    this.turn = this.together ? 1 : 0;
  }

  // writes the legs and the height of the pelvis into the pose
  step(out: Pose, seconds: number): void {
    const moving = this.moving;
    const planted = other(moving);
    this.since += seconds;
    this.aim();
    if (this.together || !this.grounded || this.since > liftLead) this.approach(moving, seconds);
    // the first foot stretches again and takes the pelvis up
    if (this.turn === 1) this.approach(planted, seconds);
    for (const side of sides) {
      const lifts = side === moving && !this.together;
      const wanted = lifts ? lift * min(1, this.off(side) * 4) : 0;
      pull(this.legs[side].up, wanted, settleRate, seconds);
      this.write(out, side);
    }
    this.rest(out, planted, seconds);

    if (this.since <= liftLead) return;
    if (this.turn === 0 && this.off(moving) < nearly) {
      this.turn = 1;
      this.start(planted, true);
    } else if (this.turn === 1 && this.settled()) this.turn = 2;
  }

  // the second foot goes to its standing place, the first one beside the other foot
  private aim(): void {
    this.goal.set(this.still);
    if (this.turn > 0) return;
    this.goal[Joint.height] = this.height;
    footOf(this.still, this.moving, this.foot);
    this.foot.z = 0;
    reachFoot(this.goal, this.moving, this.foot);
  }

  private approach(side: Side, seconds: number): void {
    const { thigh, knee } = this.legs[side];
    pull(thigh, this.goal[thighOf[side]]!, settleRate, seconds);
    pull(knee, this.goal[kneeOf[side]]!, settleRate, seconds);
  }

  private start(side: Side, grounded: boolean): void {
    this.moving = side;
    this.grounded = grounded;
    this.since = 0;
  }

  private write(out: Pose, side: Side): void {
    const { thigh, knee, up } = this.legs[side];
    out[thighOf[side]] = thigh.value;
    out[kneeOf[side]] = Math.max(0, knee.value);
    liftFoot(out, side, up.value);
  }

  // the pelvis goes where the standing leg has its sole on the floor, never a foot below it
  private rest(out: Pose, support: Side, seconds: number): void {
    out[Joint.height] = this.height;
    this.height -= this.corner(out, support) * min(1, seconds * settleRate);
    out[Joint.height] = this.height;
    out[Joint.height]! -= min(0, this.corner(out, 0), this.corner(out, 1));
  }

  private corner(pose: Pose, side: Side): number {
    footOf(pose, side, this.foot);
    return lowestCorner(pose, side, this.foot);
  }

  private settled(): boolean {
    const { up: left } = this.legs[0];
    const { up: right } = this.legs[1];
    return this.off(0) + left.value < nearly && this.off(1) + right.value < nearly;
  }

  // radians that the leg still has to go
  private off(side: Side): number {
    const { thigh, knee } = this.legs[side];
    return (
      abs(thigh.value - this.goal[thighOf[side]]!) + abs(knee.value - this.goal[kneeOf[side]]!)
    );
  }
}
