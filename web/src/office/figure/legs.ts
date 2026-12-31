import { Joint } from './pose';
import type { Pose } from './poseId';
import { bones } from './skeleton';

export type Side = 0 | 1; // left, right

// the shoe is rigid to the shin:sole below the knee, heel and toe from the shin axis
export const shoe = Object.freeze({ heel: -0.074, toe: 0.158, sole: 0.482 });

const thigh = -bones[8]!.y;
const hipRest = bones[0]!.y + bones[7]!.y;

export const legReach = thigh + shoe.sole;
export const thighOf = [Joint.thighLeft, Joint.thighRight] as const;
export const kneeOf = [Joint.kneeLeft, Joint.kneeRight] as const;

// the point of the sole under the shin, z ahead of the hip, y above the floor
export interface Foot {
  z: number;
  y: number;
}

export function footOf(pose: Pose, leg: Side, out: Foot): void {
  const upper = pose[thighOf[leg]]!;
  const lower = upper + pose[kneeOf[leg]]!;
  out.z = -thigh * Math.sin(upper) - shoe.sole * Math.sin(lower);
  out.y = hipRest + pose[Joint.height]! - thigh * Math.cos(upper) - shoe.sole * Math.cos(lower);
}

// bends one leg so that its foot comes there, the pelvis keeps its height
export function reachFoot(pose: Pose, leg: Side, foot: Foot): void {
  const down = hipRest + pose[Joint.height]! - foot.y;
  const far = Math.min(legReach, Math.hypot(foot.z, down));
  const squares = thigh * thigh - shoe.sole * shoe.sole;
  const open = (far * far + squares) / (2 * thigh * far);
  const bent = (far * far - thigh * thigh - shoe.sole ** 2) / (2 * thigh * shoe.sole);
  pose[thighOf[leg]] = -Math.atan2(foot.z, down) - Math.acos(Math.min(1, open));
  pose[kneeOf[leg]] = Math.acos(Math.min(1, bent));
}

// pulls a foot off the floor: the knee bends and the thigh comes forward
export function liftFoot(pose: Pose, leg: Side, by: number): void {
  pose[thighOf[leg]]! -= by * 0.7;
  pose[kneeOf[leg]]! += by * 1.35;
}

// the height of the lower end of a sole whose point under the shin is at this foot
export function lowestCorner(pose: Pose, leg: Side, foot: Foot): number {
  const tilt = Math.sin(pose[thighOf[leg]]! + pose[kneeOf[leg]]!);
  return foot.y + Math.min(-shoe.heel * tilt, -shoe.toe * tilt);
}
