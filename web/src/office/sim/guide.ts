import { pace } from '../../motion/pace';
import type { Side } from '../figure/legs';
import type { Pose } from '../figure/poseId';
import type { Point, Seat } from '../floor/shapes';
import { wrap } from './angle';
import type { Drift } from './drift';
import type { Posture } from './posture';
import { feetAt, headingAt, type SitValue } from './sitting';
import type { Turning } from './turning';

const lastSteps = 0.9; // metres that are stepped to the goal

export interface Stand {
  x: number;
  z: number;
  yaw: number;
}

export interface Hips extends Stand {
  y: number;
}

// what the feet have to know about the way of their body
export interface Guide {
  readonly walks: boolean; // the pose is the one of the gait
  readonly strides: boolean; // in full gait, the pose leads the swinging foot
  readonly astray: number; // radians between the way it goes and the way it faces
  readonly busy: boolean; // the body moves or turns
  readonly gathers: boolean; // it stopped, its legs still come together
  readonly stands: boolean; // in the pose of the place
  readonly speed: number;
  readonly hurry: number; // 0 to 1, the quicker the way or the turn
  readonly seat: Pose | null; // the pose whose feet are the goal, on the seat
  part(leg: Side): number; // of the gait, below a half the foot is down
  after(seconds: number, out: Stand, seated: boolean): void; // the middle between the feet
}

// what a body shows of its way
export interface Guided extends Readonly<Hips> {
  readonly speed: number;
  readonly wanted: number; // yaw
  readonly stops: number | null; // metres until it stands
  readonly drift: Drift;
  readonly turning: Turning;
  readonly sit: SitValue;
  readonly sitting: boolean; // on the way down
  readonly usedSeat: Seat | null;
  readonly entry: Point | null;
  readonly startYaw: number;
  readonly posture: Posture;
}

export class BodyGuide implements Guide {
  constructor(private readonly body: Guided) {}

  get walks(): boolean {
    return !this.body.usedSeat && this.body.posture.striding;
  }

  get strides(): boolean {
    const { stops } = this.body;
    return this.walks && (stops === null || stops > lastSteps);
  }

  get astray(): number {
    const { wanted, yaw, drift } = this.body;
    // who hardly moves goes where he wants to look
    const x = drift.x + pace.faced * Math.sin(wanted);
    const z = drift.z + pace.faced * Math.cos(wanted);
    return Math.abs(wrap(Math.atan2(x, z) - yaw));
  }

  get busy(): boolean {
    const { sit, speed, turning } = this.body;
    const { value } = sit;
    return (
      (value > 0 && value < 1) || speed > pace.shuffle || Math.abs(turning.speed) > pace.turnShuffle
    );
  }

  get gathers(): boolean {
    return !this.body.usedSeat && !this.busy && !this.body.posture.stands;
  }

  get stands(): boolean {
    return !this.body.usedSeat && !this.busy && this.body.posture.stands;
  }

  get speed(): number {
    return this.body.speed;
  }

  get hurry(): number {
    const { wanted, yaw, speed } = this.body;
    const turning = Math.abs(wrap(wanted - yaw)) / 1.2;
    return Math.min(1, Math.max(speed / pace.walk, turning));
  }

  get seat(): Pose | null {
    const { usedSeat, sitting, sit, posture } = this.body;
    if (!usedSeat || !sitting) return null;
    // a chair rolls in first, or the leg would have to reach far ahead
    return sit.value > (usedSeat.chair ? 0.82 : 0.66) ? posture.seatPose : null;
  }

  part(leg: Side): number {
    return this.body.posture.partOf(leg);
  }

  after(seconds: number, out: Stand, seated: boolean): void {
    const { x, z, usedSeat, entry, sit, sitting, stops, drift, turning } = this.body;
    if (usedSeat && seated) {
      out.x = usedSeat.x;
      out.z = usedSeat.z;
      out.yaw = usedSeat.yaw;
    } else if (usedSeat) {
      feetAt(out, usedSeat, entry!, sit.after(seconds, sitting));
      out.yaw = this.seatYaw(usedSeat, seconds);
    } else {
      out.x = x;
      out.z = z;
      drift.ahead(out, seconds, stops);
      out.yaw = turning.after(seconds);
    }
  }

  // the body turns a little behind its goal
  private seatYaw(seat: Seat, seconds: number): number {
    const { sit, sitting, startYaw } = this.body;
    const value = sit.after(Math.max(0, seconds - 2 / pace.turnRate), sitting);
    return headingAt(seat, startYaw, value);
  }
}
