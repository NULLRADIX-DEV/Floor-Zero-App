import { shoe } from '../../src/office/figure/legs';
import { standardLook } from '../../src/office/figure/look';
import { Joint } from '../../src/office/figure/pose';
import { scaleOf } from '../../src/office/figure/skeleton';
import { ankle } from '../../src/office/figure/sole';
import { local } from '../../src/office/floor/local';
import type { Seat, Spot } from '../../src/office/floor/shapes';
import { archiveSpots, pauseSpots, planningSpots } from '../../src/office/floor/spots';
import { Body } from '../../src/office/sim/body';
import { Steering } from '../../src/office/sim/ceo';
import { posed } from './figurePoints';
import { frame } from './officeRun';
import { sitAndRise } from './sitRun';

type Point = [x: number, y: number, z: number];

// one figure in one frame, places on the floor of the office
export interface Look {
  yaw: number;
  speed: number;
  seated: number;
  carried: boolean[]; // left and right shoe stand
  pelvis: Point;
  heels: Point[];
  toes: Point[];
  knees: Point[];
  legs: number[]; // all joints that are solved from the shoes
  twist: number;
}

const sides = [0, 1] as const;
const solved = Object.entries(Joint)
  .filter(([name]) => /^(height|thigh|knee|leg|twist|ankle)/.test(name))
  .map(([, joint]) => joint);

export function look(body: Body): Look {
  const point = posed(body.pose);
  const scale = scaleOf(body.id);
  const at = (bone: string, y = 0, z = 0): Point => {
    const seen = point(bone, 0, y, z);
    const on = local(body, seen.x * scale, seen.z * scale);
    return [on.x, body.y + seen.y * scale, on.z];
  };
  const both = (bone: string, y = 0, z = 0) => [at(`${bone}Left`, y, z), at(`${bone}Right`, y, z)];
  return {
    yaw: body.yaw,
    speed: body.speed,
    seated: body.seated,
    carried: sides.map((leg) => body.feet.carries(leg)),
    pelvis: at('pelvis'),
    heels: both('foot', -ankle, shoe.heel),
    toes: both('foot', -ankle, shoe.toe),
    knees: both('shin'),
    legs: solved.map((joint) => body.pose[joint]!),
    twist: Math.max(...[Joint.twistLeft, Joint.twistRight].map((it) => Math.abs(body.pose[it]!))),
  };
}

const spots = [...pauseSpots, ...archiveSpots, ...planningSpots];
const spotNamed = (id: string): Spot => spots.find((spot) => spot.id === id)!;
const poseOf = ({ seat, pose }: Spot) => (seat ? (seat.chair ? 'type' : 'sofa') : pose);

const person = (id: string) => new Body(id, standardLook(id, 'backend'));

export type Keys = [seconds: number, x: number, z: number, run?: boolean];

// the CEO at a free place, steered by hand
export function driven(keys: readonly Keys[], from = { x: 10, z: 8 }, id = 'ceo'): Look[] {
  const body = person(id);
  const steering = new Steering();
  body.aim({ ...spotNamed('bar-1'), ...from, id: 'start', yaw: 0, pair: null }, 'stand');
  body.settle(0);
  body.release(steering);
  const seen: Look[] = [];
  for (const [seconds, x, z, run = false] of keys) {
    steering.take(x || z ? { x, z, run } : null);
    for (let left = Math.round(seconds / frame); left > 0; left -= 1) {
      body.step((seen.length + 1) * frame, frame, [], steering);
      seen.push(look(body));
    }
  }
  return seen;
}

// from one spot to the next and a second and a half after it stands there
export function walked(from: string, to: string): Look[] {
  const body = person('walker');
  body.aim(spotNamed(from), poseOf(spotNamed(from)));
  body.settle(5);
  body.aim(spotNamed(to), poseOf(spotNamed(to)));
  const seen: Look[] = [];
  for (let left = 90; left > 0 && seen.length < 4000;) {
    body.step(5 + (seen.length + 1) * frame, frame, [], null);
    seen.push(look(body));
    if (body.spot?.id === to) left -= 1;
  }
  return seen;
}

export function seated(seat: Seat): Look[] {
  const seen: Look[] = [];
  sitAndRise(seat, (body) => seen.push(look(body)));
  return seen;
}

const distance = (a: Point, b: Point) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
const along = (from: Point, to: Point, part: number): Point => [
  from[0] + (to[0] - from[0]) * part,
  from[1] + (to[1] - from[1]) * part,
  from[2] + (to[2] - from[2]) * part,
];

// metres between the middle lines of both shoes
export function apart({ heels, toes }: Look): number {
  let least = Infinity;
  for (let one = 0; one <= 8; one += 1)
    for (let two = 0; two <= 8; two += 1)
      least = Math.min(
        least,
        distance(along(heels[0]!, toes[0]!, one / 8), along(heels[1]!, toes[1]!, two / 8)),
      );
  return least;
}

// metres the left foot stands to the left of the right one, seen from the figure
export function width({ heels, yaw }: Look): number {
  const [left, right] = heels as [Point, Point];
  return (left[0] - right[0]) * Math.cos(yaw) - (left[2] - right[2]) * Math.sin(yaw);
}

export const least = (seen: readonly Look[], of: (one: Look) => number): number =>
  Math.min(...seen.map(of));

// on foot
export const lowestPelvis = (seen: readonly Look[]) =>
  least(seen, (one) => (one.seated > 0 ? Infinity : one.pelvis[1]));

const lowEnd = ({ heels, toes }: Look, leg: 0 | 1) => Math.min(heels[leg]![1], toes[leg]![1]);

export const lowestShoe = (seen: readonly Look[]) =>
  least(seen, (one) => Math.min(lowEnd(one, 0), lowEnd(one, 1)));

// metres a shoe has at least below it in the middle of its steps
export function swingHeight(seen: readonly Look[]): number {
  let lowest = Infinity;
  for (const leg of sides) {
    let from = -1;
    seen.forEach(({ carried }, index) => {
      if (!carried[leg]) {
        if (from < 0) from = index;
        return;
      }
      const long = index - from;
      if (from >= 0 && long > 12)
        for (let at = from + Math.round(long * 0.3); at < from + long * 0.7; at += 1)
          lowest = Math.min(lowest, lowEnd(seen[at]!, leg));
      from = -1;
    });
  }
  return lowest;
}

// metres the lower end of a shoe slides at most in one stance
export function slid(seen: readonly Look[]): number {
  const way = [0, 0];
  let longest = 0;
  seen.slice(1).forEach((now, index) => {
    const before = seen[index]!;
    for (const leg of sides) {
      const stays = before.carried[leg] && now.carried[leg];
      const end = before.heels[leg]![1] <= before.toes[leg]![1] ? 'heels' : 'toes';
      const [from, to] = [before[end][leg]!, now[end][leg]!];
      way[leg] = stays ? way[leg]! + Math.hypot(to[0] - from[0], to[2] - from[2]) : 0;
      longest = Math.max(longest, way[leg]!);
    }
  });
  return longest;
}

// metres the way of a point changes at most from one frame to the next
export function jolt(seen: readonly Look[], of: 'knees' | 'heels'): number {
  let most = 0;
  for (let index = 2; index < seen.length; index += 1)
    for (const leg of sides) {
      const [a, b, c] = [index - 2, index - 1, index].map((at) => seen[at]![of][leg]!);
      most = Math.max(most, distance(along(a!, c!, 0.5), b!) * 2);
    }
  return most;
}

// the largest change of the speed of a leg joint from one frame to the next, in rad/s
export function legJump(seen: readonly Look[]): number {
  let most = 0;
  for (let index = 2; index < seen.length; index += 1)
    seen[index]!.legs.forEach((value, joint) => {
      const change = value - 2 * seen[index - 1]!.legs[joint]! + seen[index - 2]!.legs[joint]!;
      most = Math.max(most, Math.abs(change) / frame);
    });
  return most;
}
