import { poseSize } from '../../src/office/figure/pose';
import type { Pose } from '../../src/office/figure/poseId';
import { Walk } from '../../src/office/figure/walk';
import { pace } from '../../src/motion/pace';
import { contacts, type Contact } from './measureSlide';

export interface Moment {
  way: number; // covered until here
  speed: number;
  pose: Pose;
  feet: Contact[][];
}

export const frame = 1 / 60;

// a figure that covers the given speed in every frame
export function walked(speeds: readonly number[], walk = new Walk(1.37)): Moment[] {
  let way = 0;
  return speeds.map((speed) => {
    way += speed * frame;
    walk.step(speed, frame);
    const pose = new Float32Array(poseSize);
    walk.pose(pose, 0, 0);
    return { way, speed, pose, feet: contacts(pose, way) };
  });
}

// speeds up, walks, brakes in time and then stands for a second
export function trip(top: number, way: number): number[] {
  const speeds: number[] = [];
  let left = way;
  let speed = 0;
  while (left > 0.004) {
    speed = Math.min(top, speed + pace.speedUp * frame, Math.sqrt(2 * pace.slowDown * left));
    left -= speed * frame;
    speeds.push(speed);
  }
  return [...speeds, ...new Array<number>(90).fill(0)];
}

// metres the lowest point of the shoes moves over the floor while it touches it
export function glided(moments: readonly Moment[]): number {
  let sum = 0;
  for (let index = 1; index < moments.length; index += 1) {
    const points = moments[index - 1]!.feet.flatMap((foot, leg) =>
      foot.map((at, point) => ({ leg, point, ...at })),
    );
    const low = points.reduce((found, at) => (at.y < found.y ? at : found));
    if (low.y < 0.012) sum += Math.abs(moments[index]!.feet[low.leg]![low.point]!.z - low.z);
  }
  return sum;
}

// the largest change of a joint speed from one frame to the next, in rad/s
export function largestJump(moments: readonly Moment[]): number {
  let largest = 0;
  for (let index = 2; index < moments.length; index += 1) {
    const [first, second, third] = [index - 2, index - 1, index].map((at) => moments[at]!.pose);
    third!.forEach((value, joint) => {
      const change = value - 2 * second![joint]! + first![joint]!;
      largest = Math.max(largest, Math.abs(change) / frame);
    });
  }
  return largest;
}
