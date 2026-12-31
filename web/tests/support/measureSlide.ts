import { shoe } from '../../src/office/figure/legs';
import { ankle } from '../../src/office/figure/sole';
import type { Pose } from '../../src/office/figure/poseId';
import { posed } from './figurePoints';

export interface Contact {
  y: number;
  z: number; // on the floor, along the way
}

const legs = ['footLeft', 'footRight'];
const alongSole = [shoe.heel, 0, shoe.toe / 2, shoe.toe];

// some points of both soles of a figure that has covered this way
export function contacts(pose: Pose, way: number): Contact[][] {
  const point = posed(pose);
  return legs.map((leg) =>
    alongSole.map((along) => {
      const at = point(leg, 0, -ankle, along);
      return { y: at.y, z: way + at.z };
    }),
  );
}

// speed on the floor of the lowest point of the shoes while the figure covers ground
export function measureSlide(walk: (phase: number) => Pose, speed: number, stride: number) {
  const step = 1 / 240;
  const frames = Array.from({ length: 2400 }, (_, frame) => {
    const way = frame * step * speed;
    const pose = walk(way * stride);
    return { soles: contacts(pose, way), head: posed(pose)('head').y };
  });

  let sum = 0;
  let worst = 0;
  let lowest = Infinity;
  let highest = -Infinity;
  let grounded = 0;
  for (let frame = 1; frame < frames.length; frame += 1) {
    const points = frames[frame - 1]!.soles.flatMap((sole, leg) =>
      sole.map((at, index) => ({ leg, index, ...at })),
    );
    const low = points.reduce((found, at) => (at.y < found.y ? at : found));
    lowest = Math.min(lowest, low.y);
    highest = Math.max(highest, low.y);
    if (low.y > 0.02) continue;
    const slide = Math.abs(frames[frame]!.soles[low.leg]![low.index]!.z - low.z) / step;
    sum += slide;
    worst = Math.max(worst, slide);
    grounded += 1;
  }
  const heads = frames.map((frame) => frame.head);
  return {
    mean: sum / grounded,
    worst,
    lowest,
    highest,
    flight: 1 - grounded / (frames.length - 1),
    bob: Math.max(...heads) - Math.min(...heads),
  };
}
