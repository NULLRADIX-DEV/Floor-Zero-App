import { pace } from '../../motion/pace';
import { ease } from './ease';
import { Joint, poseSize } from './pose';
import type { Pose } from './poseId';
import { stand } from './poses/place';

const { sin, cos, min, max, PI } = Math;

const fastest = 1.45;

// waves over two steps (mean, then cos and sin), fitted so that the planted shoe rests
const walking = {
  thigh: [-0.0831, -0.4079, 0.1679, 0.0534, 0.0468, 0.0341, -0.0226],
  knee: [0.42, -0.0978, -0.4435, -0.1749, 0.1678, -0.0037, 0.0716],
  height: [-0.0049, -0.0147, -0.0062],
};
// a longer way per step with both feet in the air in between
const running = {
  thigh: [-0.2213, -0.541, 0.2449, 0.1212, 0.036, 0.1542, -0.052],
  knee: [0.9077, -0.345, -0.4148, -0.2764, 0.3112, -0.1839, 0.0985],
  height: [-0.0211, -0.0186, -0.0203],
};

function wave(shape: readonly number[], angle: number): number {
  let value = shape[0]!;
  for (let order = 1; order <= 3; order += 1)
    value += shape[2 * order - 1]! * cos(order * angle) + shape[2 * order]! * sin(order * angle);
  return value;
}

const mix = (from: number, to: number, part: number) => from + (to - from) * part;

const bend = (part: 'thigh' | 'knee', angle: number, run: number) =>
  mix(wave(walking[part], angle), wave(running[part], angle), run);

const rise = (shape: readonly number[], phase: number) =>
  shape[0]! + shape[1]! * cos(2 * phase) + shape[2]! * sin(2 * phase);

// 0 stands, 1 walks, above it runs
export function strengthOf(speed: number): number {
  if (speed <= pace.walk) return max(0, speed) / pace.walk;
  return 1 + (fastest - 1) * min(1, (speed - pace.walk) / (pace.run - pace.walk));
}

const runOf = (strength: number) => ease(1, fastest, strength);

// 0 walks, 1 runs
export const runShare = (speed: number): number => runOf(strengthOf(speed));

// radians per metre: chosen so that the planted foot rests between walk and run too
export const strideAt = (run: number): number => 1 / mix(1 / pace.stride, 1 / pace.runStride, run);

export const strideOf = (speed: number): number => strideAt(runShare(speed));

// the gait in full swing
export function gaitPose(out: Pose, phase: number, run: number, seed: number): void {
  const ahead = cos(phase); // 1 when the left foot lands
  const own = 1 + sin(seed * 2) * 0.12;
  const swing = (0.4 + run * 0.45) * own;
  out[Joint.thighLeft] = bend('thigh', phase, run);
  out[Joint.kneeLeft] = bend('knee', phase, run);
  out[Joint.thighRight] = bend('thigh', phase + PI, run);
  out[Joint.kneeRight] = bend('knee', phase + PI, run);
  out[Joint.height] = mix(rise(walking.height, phase), rise(running.height, phase), run);
  out[Joint.lean] = 0.07 + run * 0.13;
  out[Joint.turn] = ahead * (0.1 + run * 0.05) * own;
  out[Joint.headPitch] = 0.02 - run * 0.08;
  out[Joint.headTurn] = -out[Joint.turn]!;
  out[Joint.hipRoll] = sin(phase) * 0.018;
  out[Joint.legSpread] = 0.025;
  out[Joint.armLeftPitch] = ahead * swing - 0.05;
  out[Joint.armRightPitch] = -ahead * swing - 0.05;
  out[Joint.armLeftRoll] = 0.08;
  out[Joint.armRightRoll] = -0.08;
  out[Joint.armLeftTwist] = 0;
  out[Joint.armRightTwist] = 0;
  out[Joint.elbowLeft] = -0.22 - run * 1.15 - (1 - ahead) * 0.14;
  out[Joint.elbowRight] = -0.22 - run * 1.15 - (1 + ahead) * 0.14;
}

const still = new Float32Array(poseSize);

// phase is the covered way times strideOf the speed, so nobody walks on the spot
export function walkPose(out: Pose, phase: number, strength: number, seed: number): void {
  stand(still, 0, seed);
  gaitPose(out, phase, runOf(strength), seed);
  const share = ease(0, 0.5, strength);
  for (let joint = 0; joint < poseSize; joint += 1)
    out[joint] = still[joint]! + (out[joint]! - still[joint]!) * share;
}
