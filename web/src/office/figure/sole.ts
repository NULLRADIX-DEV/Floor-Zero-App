import { kneeOf, shoe, thighOf, type Side } from './legs';
import { Joint } from './pose';
import type { Pose } from './poseId';
import { bones } from './skeleton';

const { sin, cos, min, max } = Math;

const thigh = -bones[8]!.y;
const shin = -bones[11]!.y;
const hipBelow = bones[7]!.y;
const pelvisRest = bones[0]!.y;
const hipAside = bones[7]!.x;
export const ankle = 0.082; // metres above the sole

const kneeShare = 0.6; // of the turn of a shoe, the ankle does the rest
const softest = 0.3; // radians a knee keeps when the leg is as long as it gets
const far = (knee: number) => Math.sqrt(thigh ** 2 + shin ** 2 + 2 * thigh * shin * cos(knee));
const longest = far(0.1);
const easy = far(softest); // up to here a leg reaches exactly

const twistOf = [Joint.twistLeft, Joint.twistRight] as const;
const ankleOf = [Joint.ankleLeft, Joint.ankleRight] as const;
const ankleTurnOf = [Joint.ankleLeftTurn, Joint.ankleRightTurn] as const;
const ankleRollOf = [Joint.ankleLeftRoll, Joint.ankleRightRoll] as const;
const asideOf = (leg: Side) => (leg === 0 ? hipAside : -hipAside);

// the point of a sole under the ankle, seen from the figure: x left, y up, z ahead
export interface Sole {
  x: number;
  y: number;
  z: number;
  yaw: number;
  pitch: number; // above 0 the heel is up
}

export const soleAt = (): Sole => ({ x: 0, y: 0, z: 0, yaw: 0, pitch: 0 });

// how far the point under the ankle is above the lowest end of the sole
export const tipped = (pitch: number): number => max(shoe.toe * sin(pitch), shoe.heel * sin(pitch));

// the same without its edge at a flat sole, for a foot in the air
export function softlyTipped(pitch: number): number {
  const edge = 0.05;
  const tilt = sin(pitch);
  const middle = (shoe.toe + shoe.heel) / 2;
  const half = (shoe.toe - shoe.heel) / 2;
  return middle * tilt + half * (Math.sqrt(tilt * tilt + edge * edge) - edge);
}

// how far that point goes ahead when the sole rolls over its toe or its heel
export const rolled = (pitch: number): number =>
  (pitch > 0 ? shoe.toe : shoe.heel) * (1 - cos(pitch));

const rollOf = (pose: Pose, leg: Side): number =>
  pose[Joint.legsAside]! + (leg === 0 ? 1 : -1) * pose[Joint.legSpread]!;

function setRoll(pose: Pose, leg: Side, roll: number): void {
  const left = leg === 0 ? roll : rollOf(pose, 0);
  const right = leg === 1 ? roll : rollOf(pose, 1);
  pose[Joint.legSpread] = (left - right) / 2;
  pose[Joint.legsAside] = (left + right) / 2;
}

// a point that is carried from the shoe up to the figure, one joint after the other
const tip = { x: 0, y: 0, z: 0 };
const ahead = { x: 0, y: 0, z: 0 };
const across = { x: 0, y: 0, z: 0 };
const up = { x: 0, y: 0, z: 0 };
type Vector = typeof tip;

function put(out: Vector, x: number, y: number, z: number): void {
  out.x = x;
  out.y = y;
  out.z = z;
}

const aboutX = (out: Vector, turn: number): void =>
  put(out, out.x, out.y * cos(turn) - out.z * sin(turn), out.y * sin(turn) + out.z * cos(turn));

const aboutY = (out: Vector, turn: number): void =>
  put(out, out.x * cos(turn) + out.z * sin(turn), out.y, out.z * cos(turn) - out.x * sin(turn));

const aboutZ = (out: Vector, turn: number): void =>
  put(out, out.x * cos(turn) - out.y * sin(turn), out.x * sin(turn) + out.y * cos(turn), out.z);

function carry(out: Vector, pose: Pose, leg: Side, length: number): void {
  aboutZ(out, pose[ankleRollOf[leg]]!);
  aboutX(out, pose[ankleOf[leg]]!);
  aboutY(out, pose[ankleTurnOf[leg]]!);
  out.y -= shin * length;
  aboutX(out, pose[kneeOf[leg]]!);
  out.y -= thigh * length;
  aboutZ(out, rollOf(pose, leg));
  aboutX(out, pose[thighOf[leg]]!);
  aboutY(out, pose[twistOf[leg]]!);
}

export function soleOf(pose: Pose, leg: Side, out: Sole): void {
  put(ahead, 0, 0, 1);
  carry(ahead, pose, leg, 0);
  put(across, 1, 0, 0);
  carry(across, pose, leg, 0);
  put(tip, 0, -ankle, 0);
  carry(tip, pose, leg, 1);
  tip.x += asideOf(leg);
  tip.y += hipBelow;
  aboutZ(tip, pose[Joint.hipRoll]!);
  out.x = tip.x;
  out.y = tip.y + pelvisRest + pose[Joint.height]!;
  out.z = tip.z;
  // across the shoe, so that a sole tipped past upright does not turn round
  out.yaw = Math.atan2(-across.z, across.x);
  out.pitch = Math.atan2(-ahead.y, ahead.x * sin(out.yaw) + ahead.z * cos(out.yaw));
}

const from = { x: 0, y: 0, z: 0 };

// the ankle seen from the hip of that leg
function ankleFromHip(pose: Pose, leg: Side, sole: Sole): void {
  const lean = pose[Joint.hipRoll]!;
  const ahead = ankle * sin(sole.pitch);
  const x = sole.x + ahead * sin(sole.yaw);
  const high = sole.y + ankle * cos(sole.pitch) - pelvisRest - pose[Joint.height]!;
  from.x = x * cos(lean) + high * sin(lean) - asideOf(leg);
  from.y = -x * sin(lean) + high * cos(lean) - hipBelow;
  from.z = sole.z + ahead * cos(sole.yaw);
}

// metres the pelvis has to come down so that the leg reaches this sole with a soft knee
export function lack(pose: Pose, leg: Side, sole: Sole): number {
  ankleFromHip(pose, leg, sole);
  return -from.y - Math.sqrt(max(0.01, easy ** 2 - from.x ** 2 - from.z ** 2));
}

// a leg that gets too long gives in softly and never snaps straight
function within(distance: number): number {
  if (distance <= easy) return distance;
  const room = longest - easy;
  return easy + room * Math.tanh((distance - easy) / room);
}

// turns the ankle so that the sole lies as wanted, whatever the leg above it does
function level(pose: Pose, leg: Side, roll: number, sole: Sole): void {
  const [upper, knee] = [pose[thighOf[leg]]!, pose[kneeOf[leg]]!];
  const turn = sole.yaw - pose[twistOf[leg]]!;
  put(ahead, 0, 0, 1);
  aboutX(ahead, sole.pitch);
  aboutY(ahead, turn);
  aboutX(ahead, -upper);
  aboutZ(ahead, -roll);
  aboutX(ahead, -knee);
  pose[ankleOf[leg]] = Math.asin(max(-1, min(1, -ahead.y)));
  pose[ankleTurnOf[leg]] = Math.atan2(ahead.x, ahead.z);
  put(up, 0, 1, 0);
  aboutX(up, knee);
  aboutZ(up, roll);
  aboutX(up, upper);
  aboutY(up, -turn);
  aboutX(up, -sole.pitch);
  pose[ankleRollOf[leg]] = Math.atan2(up.x, up.y);
}

// bends, spreads and twists one leg so that its sole comes there
export function reachSole(pose: Pose, leg: Side, sole: Sole): void {
  ankleFromHip(pose, leg, sole);
  const distance = Math.hypot(from.x, from.y, from.z);
  const part = within(distance) / distance;
  const twist = kneeShare * sole.yaw;
  const aside = (from.x * cos(twist) - from.z * sin(twist)) * part;
  const front = (from.x * sin(twist) + from.z * cos(twist)) * part;
  const down = from.y * part;
  const squares = (distance * part) ** 2;
  const bent = (squares - thigh ** 2 - shin ** 2) / (2 * thigh * shin);
  const knee = Math.acos(min(1, max(-1, bent)));
  const long = thigh + shin * cos(knee);
  const roll = Math.asin(min(1, max(-1, aside / long)));
  const pitch = Math.atan2(front, down) - Math.atan2(-shin * sin(knee), -cos(roll) * long);
  pose[thighOf[leg]] = Math.atan2(sin(pitch), cos(pitch));
  pose[kneeOf[leg]] = knee;
  pose[twistOf[leg]] = twist;
  level(pose, leg, roll, sole);
  setRoll(pose, leg, roll);
}

const read = soleAt();

export function lowestSole(pose: Pose): number {
  soleOf(pose, 0, read);
  const left = read.y - tipped(read.pitch);
  soleOf(pose, 1, read);
  return min(left, read.y - tipped(read.pitch));
}
