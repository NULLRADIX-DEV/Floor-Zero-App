import { pace } from '../../../motion/pace';
import { Joint, type PoseOf } from '../pose';
import { sitDown, stand } from './place';

const { sin, max, pow, PI } = Math;

// the seed tells the two players of a table apart
export const pingPong: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const swing = sin(time * pace.pingPong + seed * PI);
  out[Joint.height] = -0.06;
  out[Joint.lean] = 0.2;
  out[Joint.thighLeft] = -0.45;
  out[Joint.kneeLeft] = 0.55;
  out[Joint.thighRight] = -0.25;
  out[Joint.kneeRight] = 0.4;
  out[Joint.legSpread] = 0.18;
  out[Joint.turn] = swing * 0.3;
  out[Joint.armRightPitch] = -0.75 - swing * 0.25;
  out[Joint.armRightTwist] = swing * 0.7;
  out[Joint.elbowRight] = -1.1 + swing * 0.35;
  out[Joint.armLeftPitch] = -0.4;
  out[Joint.elbowLeft] = -0.9;
  out[Joint.headTurn] = -swing * 0.1;
  out[Joint.hipRoll] = swing * 0.03;
};

export const play: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  out[Joint.lean] = 0.12;
  out[Joint.headPitch] = 0.12;
  out[Joint.headTurn] = 0;
  out[Joint.armLeftPitch] = out[Joint.armRightPitch] = -0.62;
  out[Joint.elbowLeft] = -0.85 + sin(time * 7) * 0.05;
  out[Joint.elbowRight] = -0.85 + sin(time * 13) * 0.025;
  out[Joint.hipRoll] = sin(time * 1.7) * 0.03;
  out[Joint.turn] = sin(time * 1.7) * 0.05;
};

export const box: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const jab = pow(max(0, sin(((time * pace.punch) % 1) * PI)), 5);
  const second = Math.floor(time * pace.punch) % 2 === 1;
  const left = second ? jab : 0;
  const right = second ? 0 : jab;
  out[Joint.height] = -0.05 + sin(time * 9) * 0.008;
  out[Joint.lean] = 0.13;
  out[Joint.headTurn] = 0;
  out[Joint.thighLeft] = -0.4;
  out[Joint.kneeLeft] = 0.5;
  out[Joint.thighRight] = 0.12;
  out[Joint.kneeRight] = 0.4;
  out[Joint.legSpread] = 0.1;
  out[Joint.armLeftPitch] = -0.8 - left * 0.6;
  out[Joint.elbowLeft] = -2.05 + left * 1.5;
  out[Joint.armLeftTwist] = -0.3;
  out[Joint.armRightPitch] = -0.8 - right * 0.6;
  out[Joint.elbowRight] = -2.05 + right * 1.5;
  out[Joint.armRightTwist] = 0.3;
  out[Joint.turn] = left * -0.34 + right * 0.34;
};

export const stretch: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const side = sin(time * 0.8);
  out[Joint.armLeftPitch] = out[Joint.armRightPitch] = -2.85;
  out[Joint.armLeftRoll] = 0.22;
  out[Joint.armRightRoll] = -0.22;
  out[Joint.elbowLeft] = out[Joint.elbowRight] = -0.35;
  out[Joint.hipRoll] = side * 0.2;
  out[Joint.headPitch] = -0.18;
  out[Joint.headTurn] = 0;
  out[Joint.legSpread] = 0.12;
};

// a cup in the right hand, now and then it goes to the mouth
export const hold: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const sip = max(0, sin(time * 0.5 + seed)) ** 6;
  out[Joint.armRightPitch] = -0.5 - sip * 0.55;
  out[Joint.elbowRight] = -1.45 - sip * 0.6;
  out[Joint.armRightTwist] = 0.3;
  out[Joint.headTurn] = 0.2 + sin(time * 0.4) * 0.2;
};

export const talk: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  out[Joint.headPitch] = 0.02 + sin(time * 2.3) * 0.04;
  out[Joint.headTurn] = 0;
  out[Joint.armLeftPitch] = -0.35 + sin(time * 1.9 + seed) * 0.15;
  out[Joint.elbowLeft] = -1.1 + sin(time * 2.7) * 0.25;
  out[Joint.armLeftTwist] = 0.2;
  out[Joint.armRightPitch] = -0.35 + sin(time * 2.2) * 0.18;
  out[Joint.elbowRight] = -1.1 + sin(time * 1.7 + 1) * 0.3;
  out[Joint.armRightTwist] = -0.2;
};

export const talkSeated: PoseOf = (out, time, seed) => {
  talk(out, time, seed);
  sitDown(out);
  // further ahead and higher, so no hand dips into the table
  out[Joint.armLeftPitch]! -= 0.2;
  out[Joint.armRightPitch]! -= 0.2;
  out[Joint.elbowLeft]! -= 0.7;
  out[Joint.elbowRight]! -= 0.7;
};
