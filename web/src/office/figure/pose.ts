import type { Pose } from './poseId';

export const Joint = Object.freeze({
  height: 0, // metres above the rest height of the pelvis
  lean: 1,
  turn: 2,
  headPitch: 3,
  headTurn: 4,
  armLeftPitch: 5,
  armLeftRoll: 6,
  armLeftTwist: 7,
  elbowLeft: 8,
  armRightPitch: 9,
  armRightRoll: 10,
  armRightTwist: 11,
  elbowRight: 12,
  thighLeft: 13,
  kneeLeft: 14,
  thighRight: 15,
  kneeRight: 16,
  hipRoll: 17,
  legSpread: 18,
  legsAside: 19, // both legs to the same side
  twistLeft: 20,
  twistRight: 21,
  ankleLeft: 22,
  ankleRight: 23,
  ankleLeftTurn: 24,
  ankleRightTurn: 25,
  ankleLeftRoll: 26,
  ankleRightRoll: 27,
});

export const poseSize = 28;

export type PoseOf = (out: Pose, time: number, seed: number) => void;

const still = -1;

// per bone the joints about x, y and z, the sign of z and what comes on top of z, in the order
// of bones
const turns = Object.freeze([
  [still, still, Joint.hipRoll, 1],
  [Joint.lean, Joint.turn, still, 1],
  [Joint.headPitch, Joint.headTurn, still, 1],
  [Joint.armLeftPitch, Joint.armLeftTwist, Joint.armLeftRoll, 1],
  [Joint.elbowLeft, still, still, 1],
  [Joint.armRightPitch, Joint.armRightTwist, Joint.armRightRoll, 1],
  [Joint.elbowRight, still, still, 1],
  [Joint.thighLeft, Joint.twistLeft, Joint.legSpread, 1, Joint.legsAside],
  [Joint.kneeLeft, still, still, 1],
  [Joint.thighRight, Joint.twistRight, Joint.legSpread, -1, Joint.legsAside],
  [Joint.kneeRight, still, still, 1],
  [Joint.ankleLeft, Joint.ankleLeftTurn, Joint.ankleLeftRoll, 1],
  [Joint.ankleRight, Joint.ankleRightTurn, Joint.ankleRightRoll, 1],
] as const);

// angles for the rotation order YXZ
export function eachTurn(
  pose: Pose,
  turn: (bone: number, x: number, y: number, z: number) => void,
): void {
  for (let bone = 0; bone < turns.length; bone += 1) {
    const joints = turns[bone]!;
    const x = joints[0] === still ? 0 : pose[joints[0]]!;
    const y = joints[1] === still ? 0 : pose[joints[1]]!;
    const z = joints[2] === still ? 0 : pose[joints[2]]! * joints[3];
    const more = joints[4] === undefined ? 0 : pose[joints[4]]!;
    turn(bone, x, y, z + more);
  }
}
