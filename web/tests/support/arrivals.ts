import type { Pose } from '../../src/office/figure/poseId';
import { shoe } from '../../src/office/figure/legs';
import { scaleOf } from '../../src/office/figure/skeleton';
import { ankle } from '../../src/office/figure/sole';
import type { Spot } from '../../src/office/floor/shapes';
import { Body } from '../../src/office/sim/body';
import { posed } from './figurePoints';

export const frame = 1 / 60;

export interface Sole {
  x: number; // on the floor of the office
  y: number;
  z: number; // on the floor, or ahead of the hip in the frame of the figure
}

export interface Arrival {
  stands: number; // the first frame in which the body is at its goal and does not move
  frames: { speed: number; pose: Pose; feet: Sole[]; soles: Sole[][] }[];
  skate(from: number, to: number): number;
}

const legs = ['footLeft', 'footRight'];
const alongSole = [shoe.heel, 0, shoe.toe / 2, shoe.toe];

function look(body: Body) {
  const point = posed(body.pose);
  const scale = scaleOf(body.id);
  const [cos, sin] = [Math.cos(body.yaw) * scale, Math.sin(body.yaw) * scale];
  const soles = legs.map((leg) =>
    alongSole.map((along) => {
      const at = point(leg, 0, -ankle, along);
      return {
        y: at.y,
        x: body.x + at.x * cos + at.z * sin,
        z: body.z - at.x * sin + at.z * cos,
      };
    }),
  );
  const feet = legs.map((leg) => {
    const at = point(leg, 0, -ankle, 0);
    return { x: at.x, y: at.y, z: at.z };
  });
  return { speed: body.speed, pose: Float32Array.from(body.pose), feet, soles };
}

// metres the lowest point of each shoe moves while it is on the floor, both feet added
function skated(frames: Arrival['frames'], from: number, to: number): number {
  let sum = 0;
  for (let index = Math.max(1, from); index < Math.min(to, frames.length); index += 1)
    frames[index - 1]!.soles.forEach((sole, leg) => {
      let low = 0;
      sole.forEach((at, point) => {
        if (at.y < sole[low]!.y) low = point;
      });
      if (sole[low]!.y > 0.012) return;
      const now = frames[index]!.soles[leg]![low]!;
      sum += Math.hypot(now.x - sole[low]!.x, now.z - sole[low]!.z);
    });
  return sum;
}

export function arrival(from: Spot, to: Spot): Arrival {
  const body = new Body('walker', {
    hair: 'short',
    hairTone: 0.2,
    skin: 0.6,
    cloth: 0.5,
    width: 1,
    top: 'tee',
    extra: 'none',
  });
  body.aim(from, from.pose);
  body.settle(5);
  body.aim(to, 'stand');
  const frames: Arrival['frames'] = [];
  let time = 5;
  let stands = -1;
  for (let index = 0; index < 4000 && (stands < 0 || index < stands + 90); index += 1) {
    time += frame;
    body.step(time, frame, [], null);
    frames.push(look(body));
    if (stands < 0 && body.spot?.id === to.id && body.speed < 0.02) stands = index;
  }
  return { stands, frames, skate: (start, end) => skated(frames, start, end) };
}

// every way between these spots that is long enough to arrive properly
export function arrivals(spots: readonly Spot[]): Arrival[] {
  const found: Arrival[] = [];
  for (const from of spots)
    for (const to of spots) {
      if (from === to) continue;
      const way = arrival(from, to);
      if (way.stands > 100) found.push(way);
    }
  return found;
}
