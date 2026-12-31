import { Joint, type PoseOf } from '../pose';
import type { Pose } from '../poseId';

const { sin } = Math;

export const stand: PoseOf = (out, time, seed) => {
  out.fill(0);
  out[Joint.lean] = 0.02 + sin(time * 1.3 + seed) * 0.008;
  out[Joint.headPitch] = 0.04;
  out[Joint.headTurn] = sin(time * 0.37 + seed * 3) * 0.25;
  out[Joint.armLeftPitch] = 0.05;
  out[Joint.armLeftRoll] = 0.1;
  out[Joint.elbowLeft] = -0.18;
  out[Joint.armRightPitch] = 0.05;
  out[Joint.armRightRoll] = -0.1;
  out[Joint.elbowRight] = -0.18;
  out[Joint.hipRoll] = sin(time * 0.6 + seed) * 0.012;
  out[Joint.legSpread] = 0.05;
};

// the lower half of somebody on a chair, the upper half stays
export function sitDown(out: Pose): void {
  out[Joint.height] = -0.385;
  out[Joint.lean] = -0.03;
  out[Joint.thighLeft] = out[Joint.thighRight] = -1.52;
  out[Joint.kneeLeft] = out[Joint.kneeRight] = 1.45;
  out[Joint.legSpread] = 0.1;
}

export const rest: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  sitDown(out);
  out[Joint.armLeftPitch] = out[Joint.armRightPitch] = -0.45;
  out[Joint.elbowLeft] = out[Joint.elbowRight] = -0.85;
};

export const sofa: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  out[Joint.lean] = -0.24;
  out[Joint.headPitch] = 0.22;
  out[Joint.thighLeft] = -1.45;
  out[Joint.kneeLeft] = 1.2;
  out[Joint.thighRight] = -1.5;
  out[Joint.kneeRight] = 1.5;
  out[Joint.armLeftPitch] = out[Joint.armRightPitch] = -0.55;
  out[Joint.elbowLeft] = out[Joint.elbowRight] = -1.1;
  out[Joint.armLeftTwist] = -0.5;
  out[Joint.armRightTwist] = 0.5;
};

// leaned back, both hands behind the head
export const lean: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  const sway = sin(time * 0.6 + seed);
  out[Joint.lean] = -0.22 + sway * 0.035;
  out[Joint.turn] = sin(time * 0.41 + seed) * 0.06;
  out[Joint.hipRoll] = sway * 0.012;
  out[Joint.headPitch] = 0.03;
  out[Joint.headTurn] = sin(time * 0.29 + seed * 2) * 0.14;
  out[Joint.thighLeft] = -1.46;
  out[Joint.kneeLeft] = 1.1;
  out[Joint.thighRight] = -1.5;
  out[Joint.kneeRight] = 1.3;
  out[Joint.armLeftPitch] = out[Joint.armRightPitch] = -2.7;
  out[Joint.armLeftRoll] = 0.33;
  out[Joint.armRightRoll] = -0.25;
  out[Joint.armLeftTwist] = 1.16;
  out[Joint.armRightTwist] = -1.16;
  out[Joint.elbowLeft] = -1.76;
  out[Joint.elbowRight] = -1.68;
};
