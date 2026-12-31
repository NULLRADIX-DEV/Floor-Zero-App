import { pace } from '../../../motion/pace';
import { ease } from '../ease';
import { Joint, type PoseOf } from '../pose';
import type { Pose } from '../poseId';
import { rest, sitDown, stand } from './place';

const { sin, cos, max, PI } = Math;

const pumps = (part: number) => (part < 0.6 ? 0.5 - 0.5 * cos((2 * PI * part) / 0.3) : 0);
const late = 0.04 / pace.cheer; // the right arm follows the left one

// two pumps with both fists, then the arms open
export const cheer: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const part = max(0, time) / pace.cheer;
  const up = pumps(part);
  const open = ease(0.6, 0.82, part);
  const bend = (1 - up) * (1 - open);
  out[Joint.height] = 0.009 * bend;
  out[Joint.thighLeft] = out[Joint.thighRight] = -0.12 * bend;
  out[Joint.kneeLeft] = out[Joint.kneeRight] = 0.25 * bend;
  out[Joint.lean] = -0.02 - 0.05 * up - 0.05 * open;
  out[Joint.headPitch] = -0.1 - 0.08 * up - 0.06 * open;
  out[Joint.headTurn] = 0;
  arm(out, Joint.armLeftPitch, part, 1, 0.8);
  arm(out, Joint.armRightPitch, max(0, part - late), -1, 0.9);
};

// pitch, roll, twist and elbow of one arm lie in this order from the given joint
function arm(out: Pose, pitch: number, part: number, side: number, wide: number): void {
  const up = pumps(part);
  const open = ease(0.6, 0.82, part);
  const mix = (low: number, high: number, opened: number) =>
    (low + (high - low) * up) * (1 - open) + opened * open;
  out[pitch] = mix(-2.2, -2.95, -2.55);
  out[pitch + 1] = side * mix(0.22, 0.3, wide);
  out[pitch + 3] = mix(-1.5, -0.12, -0.25);
}

export const cheerSeated: PoseOf = (out, time, seed) => {
  cheer(out, time, seed);
  sitDown(out);
};

// forehead on the table, the arms beside it
export const slump: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  out[Joint.lean] = 1.04 + sin(time * 1.1 + seed) * 0.015;
  out[Joint.headPitch] = 0.74;
  out[Joint.headTurn] = 0.25 + sin(time * 0.21 + seed) * 0.05;
  out[Joint.hipRoll] = 0;
  out[Joint.armLeftPitch] = -0.71;
  out[Joint.armRightPitch] = -0.8;
  out[Joint.armLeftRoll] = 2.08;
  out[Joint.armRightRoll] = -2.08;
  out[Joint.armLeftTwist] = -0.88;
  out[Joint.armRightTwist] = 0.88;
  out[Joint.elbowLeft] = -1.72;
  out[Joint.elbowRight] = -1.5;
};

export const slumpStanding: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const sigh = sin(time * 1.1 + seed);
  out[Joint.height] = 0.002;
  out[Joint.lean] = 0.27 + sigh * 0.025;
  out[Joint.headPitch] = 0.55 + sin(time * 0.5 + seed) * 0.04;
  out[Joint.headTurn] = sin(time * 0.33 + seed) * 0.08;
  out[Joint.armLeftPitch] = -0.25 + sigh * 0.03;
  out[Joint.armRightPitch] = -0.3 + sigh * 0.03;
  out[Joint.armLeftRoll] = 0.06;
  out[Joint.armRightRoll] = -0.06;
  out[Joint.elbowLeft] = out[Joint.elbowRight] = -0.08;
  out[Joint.thighLeft] = out[Joint.thighRight] = -0.05;
  out[Joint.kneeLeft] = out[Joint.kneeRight] = 0.1;
};

export const wave: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  out[Joint.headTurn] = 0;
  out[Joint.armRightPitch] = -2.7;
  out[Joint.armRightRoll] = -0.35 + sin(time * 9) * 0.25;
  out[Joint.elbowRight] = -0.35;
  out[Joint.armRightTwist] = sin(time * 9) * 0.1;
};

export const dance: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const swing = sin(time * 5);
  const dip = Math.abs(swing);
  const left = max(0, swing);
  const right = max(0, -swing);
  out[Joint.height] = -0.05 - dip * 0.04;
  out[Joint.turn] = swing * 0.35;
  out[Joint.hipRoll] = swing * 0.12;
  out[Joint.thighLeft] = -0.2 - left * 0.5;
  out[Joint.kneeLeft] = 0.4 + left * 0.6;
  out[Joint.thighRight] = -0.2 - right * 0.5;
  out[Joint.kneeRight] = 0.4 + right * 0.6;
  out[Joint.armLeftPitch] = -1.2 - swing * 0.7;
  out[Joint.armRightPitch] = -1.2 + swing * 0.7;
  out[Joint.elbowLeft] = out[Joint.elbowRight] = -1.5;
  out[Joint.headTurn] = -swing * 0.2;
  out[Joint.headPitch] = dip * 0.12;
};

// these begin when they are chosen, all others swing with the time of the office
export const fromStart: ReadonlySet<PoseOf> = new Set([cheer, cheerSeated]);
