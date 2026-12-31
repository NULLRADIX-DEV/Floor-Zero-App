import { lowestSole } from '../figure/sole';
import { Joint } from '../figure/pose';
import type { Pose } from '../figure/poseId';

const dip = 0.008; // metres a sole may sink, as the look has it on the sofa

// lifts the hips as far as the soles need to stay on a floor at that height
export function keepAbove(out: Pose, floor: number, share: number): void {
  const deep = floor - dip - lowestSole(out);
  if (deep > 0) out[Joint.height]! += deep * share;
}
