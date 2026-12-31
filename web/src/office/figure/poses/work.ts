import { ease } from '../ease';
import { Joint, type PoseOf } from '../pose';
import { rest, stand } from './place';

const { sin } = Math;

export const type: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  const toMouse = ease(0.49, 0.61, sin(time * 0.31 + seed * 5));
  const blend = (keys: number, mouse: number) => keys + (mouse - keys) * toMouse;
  out[Joint.lean] = 0.1 + sin(time * 0.5 + seed) * 0.02;
  out[Joint.headPitch] = 0.1 + sin(time * 0.9 + seed) * 0.03;
  out[Joint.headTurn] = sin(time * 0.23 + seed * 2) * 0.12;
  out[Joint.armLeftPitch] = -0.5 + sin(time * 11 + seed) * 0.0076;
  out[Joint.armLeftTwist] = -0.28;
  out[Joint.elbowLeft] = -1.08 + sin(time * 15 + seed) * 0.022;
  out[Joint.armRightPitch] = blend(-0.5 + sin(time * 12 + seed) * 0.0076, -0.62);
  out[Joint.armRightTwist] = blend(0.28, -0.12);
  out[Joint.elbowRight] = blend(
    -1.08 + sin(time * 17 + seed * 2) * 0.022,
    -0.98 + sin(time * 2.2) * 0.02,
  );
};

export const think: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  out[Joint.lean] = 0.06;
  out[Joint.headPitch] = -0.03;
  out[Joint.headTurn] = 0.22;
  out[Joint.armLeftPitch] = -0.62;
  out[Joint.armLeftTwist] = -0.7;
  out[Joint.elbowLeft] = -1.25;
  out[Joint.armRightPitch] = -0.86;
  out[Joint.armRightTwist] = 0.35;
  out[Joint.elbowRight] = -2.05;
};

// eyes wander along a line and come back quicker
function readingLine(time: number): number {
  const part = (time / 3.4) % 1;
  return part < 0.78 ? 2 * ease(0, 0.78, part) - 1 : 1 - 2 * ease(0.78, 1, part);
}

export const read: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  out[Joint.lean] = 0.07 + sin(time * 0.45 + seed) * 0.015;
  out[Joint.headPitch] = 0.13 + sin(time * 0.7 + seed) * 0.02;
  out[Joint.headTurn] = readingLine(time + seed) * 0.09;
  out[Joint.armLeftPitch] = -0.29;
  out[Joint.armLeftRoll] = 0.38;
  out[Joint.armLeftTwist] = -0.42;
  out[Joint.elbowLeft] = -1.53;
  out[Joint.armRightPitch] = -0.63;
  out[Joint.armRightRoll] = -0.29;
  out[Joint.armRightTwist] = 0.03 + sin(time * 0.6 + seed) * 0.04;
  out[Joint.elbowRight] = -1.16 + sin(time * 1.7 + seed) * 0.025;
};

export const hand: PoseOf = (out, time, seed) => {
  rest(out, time, seed);
  out[Joint.lean] = 0.02;
  out[Joint.headPitch] = -0.06 + sin(time * 0.8 + seed) * 0.02;
  out[Joint.headTurn] = sin(time * 0.35 + seed) * 0.07;
  out[Joint.armLeftPitch] = -0.5;
  out[Joint.armLeftTwist] = -0.28;
  out[Joint.elbowLeft] = -1.2;
  out[Joint.armRightPitch] = -3.05;
  out[Joint.armRightRoll] = -0.14 + sin(time * 1.9 + seed) * 0.07;
  out[Joint.elbowRight] = -0.15 + sin(time * 2.7 + seed) * 0.1;
};

export const draw: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  out[Joint.headPitch] = -0.02;
  out[Joint.headTurn] = -0.1;
  out[Joint.armRightPitch] = -1.45 + sin(time * 2.3) * 0.12;
  out[Joint.armRightTwist] = sin(time * 1.4) * 0.3;
  out[Joint.elbowRight] = -0.35;
  out[Joint.armLeftPitch] = 0.02;
  out[Joint.elbowLeft] = -0.4;
};

export const search: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  const along = sin(time * 0.7 + seed);
  out[Joint.lean] = 0.02;
  out[Joint.headPitch] = -0.12 + along * 0.2;
  out[Joint.headTurn] = sin(time * 0.43) * 0.3;
  out[Joint.armRightPitch] = -1.75 + along * 0.35;
  out[Joint.elbowRight] = -0.5;
  out[Joint.armRightTwist] = 0.1;
  out[Joint.armLeftPitch] = -0.45;
  out[Joint.elbowLeft] = -1.35;
  out[Joint.armLeftTwist] = -0.4;
};

export const reach: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  out[Joint.lean] = 0.07;
  out[Joint.headPitch] = 0.22;
  out[Joint.headTurn] = 0;
  out[Joint.armRightPitch] = -1 + sin(time * 1.1) * 0.08;
  out[Joint.elbowRight] = -0.55;
  out[Joint.armLeftPitch] = -0.55;
  out[Joint.elbowLeft] = -0.95;
  out[Joint.armLeftTwist] = -0.25;
};

// behind somebody who sits, one hand on the back of the chair
export const watch: PoseOf = (out, time, seed) => {
  stand(out, time, seed);
  out[Joint.lean] = 0.34 + sin(time * 0.5 + seed) * 0.02;
  out[Joint.headPitch] = 0.03 + sin(time * 0.8 + seed) * 0.03;
  out[Joint.headTurn] = sin(time * 0.27 + seed) * 0.12;
  out[Joint.armRightPitch] = -0.62;
  out[Joint.armRightRoll] = 0.02;
  out[Joint.armRightTwist] = 0.2;
  out[Joint.elbowRight] = -1.52;
  out[Joint.armLeftPitch] = -0.2 + sin(time * 0.5 + seed) * 0.02;
  out[Joint.elbowLeft] = -0.3;
  out[Joint.thighLeft] = -0.12;
  out[Joint.kneeLeft] = 0.16;
  out[Joint.thighRight] = 0.04;
  out[Joint.kneeRight] = 0.03;
};
