import { local } from '../floor/local';
import { pieces, type Piece } from '../floor/pieces';
import { facadeHeight, sillTop } from '../scene/parts/facade/field';
import { glassTop, wallHeight } from '../scene/parts/wall/heights';

// a solid box that stands on the floor or hangs over it
interface Blocker {
  x: number;
  z: number;
  yaw: number;
  width: number;
  depth: number;
  bottom: number;
  top: number;
}

interface Point3 {
  x: number;
  y: number;
  z: number;
}

// where the lens stands over the one looked at
export interface Sightline {
  y: number; // height the lens looks at
  polar: number;
  distance: number;
}

const step = 0.2;

// middle of the head of somebody standing and sitting
export const standingHead = 1.58;
export const seatedHead = 1.22;
export const headHeight = (seated: number) => standingHead + (seatedHead - standingHead) * seated;
const skull = 0.14;
// of the head that has to be free
const face = 0.1;
// up from the middle of the head to the top of the hair
const crown = 0.24;
// a lamp that hangs lower cannot be passed with the hair free without sinking behind the glass rails
const high = 2.5;
// close enough that no tube gets through
const chinToHair = [-2, -1, 0, 1, 2, 3, 4].map((step) => (step * face) / 2);
const chest = -0.45;
// only what rises this high may not cover the chest
const tall = 1.5;
// how far down the blinds of the outer windows hang
const blinds = facadeHeight - 0.85;
// metres over which the camera comes down as a lamp slides over the head
const beside = 0.15;

// what of a piece rises high enough to stand in front of a head
function blockersOf(piece: Piece): Blocker[] {
  const box = (width: number, depth: number, top: number, bottom = 0, across = 0, along = 0) => ({
    ...local(piece, across, along),
    yaw: piece.yaw,
    width,
    depth,
    bottom,
    top,
  });
  switch (piece.kind) {
    case 'wall': {
      // the glass is seen through, the plinth, the rail above and the open door are not
      const ends = [...piece.gaps, [piece.length, piece.length] as const];
      const parts = ends.flatMap(([to], index) => {
        const from = index ? piece.gaps[index - 1]![1] : 0;
        const across = (from + to) / 2;
        const plinth = box(to - from, 0.14, wallHeight + 0.035, 0, across);
        const rail = box(to - from, 0.07, glassTop + 0.05, glassTop, across);
        return piece.low ? [plinth] : [plinth, rail];
      });
      const doors = piece.low
        ? []
        : piece.gaps.map(([from]) => {
            const yaw = piece.yaw - 1.25;
            const hinge = { ...local(piece, from + 0.05, 0.04), yaw };
            const leaf = local(hinge, 0.48, 0);
            return { ...leaf, yaw, width: 0.92, depth: 0.05, bottom: 0, top: glassTop };
          });
      return [...parts, ...doors];
    }
    case 'facade': {
      const middle = piece.length / 2;
      return [
        box(piece.length, 0.3, sillTop, 0, middle, -0.06),
        // the beam and the blinds that hang from it
        box(piece.length, 0.2, facadeHeight, blinds, middle, -0.1),
      ];
    }
    case 'kitchen':
      return [
        box(7.4, 0.62, 1.36, 0, 3.7),
        box(0.82, 0.7, 2, 0, 7.8, 0.02),
        ...[1.53, 1.93].map((y) => box(5.4, 0.24, y + 0.2, y - 0.03, 3.3, -0.2)),
      ];
    case 'shelf':
      return [box(piece.width, 0.32, piece.height)];
    case 'plant':
      // leaves are seen through here and there, only the thick of them counts
      return [box(0.55 * piece.size, 0.55 * piece.size, 1.2 * piece.size, 0.4 * piece.size)];
    case 'numberBoard':
      return [box(3.7, 0.08, 2.32, 1.2)];
    case 'planBoard':
      return [box(4.3, 0.08, 2.64, 0.78)];
    case 'taskWall':
      return [box(1.9, 0.08, 1.93, 0.75)];
    case 'phoneBooth':
      return [box(1.3, 0.06, 2.15, 0, 0, -0.57), box(1.3, 1.2, 2.25, 2.15)];
    case 'rack':
      return [box(0.62, 0.82, 2.05)];
    case 'serverTray':
      return [box(4.6, 0.4, 2.45, 2.35)];
    case 'arcade':
      return [box(0.74, 0.8, 1.86)];
    case 'lockers':
      return [box(2.08, 0.5, 1.3)];
    case 'television':
      return [box(2.2, 0.12, 1.62, 0.5)];
    case 'softbox':
      return [box(0.72, 0.35, 2.14, 1.45, 0, 0.1)];
    case 'bag':
      return [box(0.34, 0.34, piece.height, piece.height - 1.05)];
    case 'bagFrame':
      return [box(0.09, 0.09, 2.5, 0, -0.62), box(0.95, 0.07, 2.51, 2.44, -0.2)];
    case 'floorLamp':
      return [box(0.4, 0.4, 1.7, 1.42)];
    case 'memoryTree':
      return [box(1.4, 1.4, 2.2, 1.1)];
    case 'tube':
      return [box(piece.length, 0.06, 2.58, 2.54)];
    case 'pendant':
      return [box(piece.radius * 2, piece.radius * 2, piece.height + 0.22, piece.height - 0.02)];
    // nothing of these reaches a head
    case 'armchair':
    case 'beanbag':
    case 'bench':
    case 'camera':
    case 'chair':
    case 'desk':
    case 'deviceShelf':
    case 'island':
    case 'ladder':
    case 'pingPong':
    case 'planningTable':
    case 'printer':
    case 'radio':
    case 'roundTable':
    case 'slab':
    case 'sofa':
    case 'speaker':
    case 'stool':
    case 'waterCooler':
      return [];
  }
}

const blockers = pieces.flatMap(blockersOf);
// a lamp in front of the chest hides nobody
const talls = pieces
  .filter((piece) => piece.kind !== 'pendant' && piece.kind !== 'tube')
  .flatMap(blockersOf)
  .filter((one) => one.top > tall);
// so thin that it would pass between the samples of a head
const tubes = pieces.filter((piece) => piece.kind === 'tube').flatMap(blockersOf);
const lamps = pieces.filter((piece) => piece.kind === 'pendant');
const lampBoxes = lamps.flatMap(blockersOf);

// whether the line from one point to another goes through the box
function crosses(from: Point3, to: Point3, one: Blocker): boolean {
  const [cos, sin] = [Math.cos(one.yaw), Math.sin(one.yaw)];
  const turned = ({ x, y, z }: Point3) => [
    (x - one.x) * cos - (z - one.z) * sin,
    y - (one.bottom + one.top) / 2,
    (x - one.x) * sin + (z - one.z) * cos,
  ];
  const start = turned(from);
  const end = turned(to);
  const half = [one.width / 2, (one.top - one.bottom) / 2, one.depth / 2];
  let enter = 0;
  let leave = 1;
  for (let axis = 0; axis < 3; axis += 1) {
    const way = end[axis]! - start[axis]!;
    const low = (-half[axis]! - start[axis]!) / way;
    const high = (half[axis]! - start[axis]!) / way;
    enter = Math.max(enter, Math.min(low, high));
    leave = Math.min(leave, Math.max(low, high));
  }
  return enter <= leave;
}

function lensAt(at: Point3, azimuth: number, { y, polar, distance }: Sightline): Point3 {
  const flat = Math.sin(polar) * distance;
  return {
    x: at.x + Math.sin(azimuth) * flat,
    y: y + Math.cos(polar) * distance,
    z: at.z + Math.cos(azimuth) * flat,
  };
}

const samples = [
  [0, 0],
  [face, 0],
  [-face, 0],
  [0, face],
  [0, -face],
] as const;

// whether furniture covers more of the head than an edge, or the chest
export function hidden(head: Point3, azimuth: number, line: Sightline): boolean {
  const lens = lensAt(head, azimuth, line);
  const behind = (lift: number, aside: number, among: readonly Blocker[]) => {
    const point = {
      x: head.x + Math.cos(azimuth) * aside,
      y: head.y + lift,
      z: head.z - Math.sin(azimuth) * aside,
    };
    return among.some((one) => crosses(point, lens, one));
  };
  const points = samples.filter(([lift, aside]) => behind(lift, aside, blockers));
  const crossed = chinToHair.some((lift) => behind(lift, 0, tubes));
  return crossed || points.length > 1 || behind(chest, 0, talls);
}

// the wanted angle if it is free, else the free one nearest to the face
export function clearAzimuth(
  head: Point3,
  line: Sightline,
  wanted: number,
  facing: number,
): number {
  if (!hidden(head, wanted, line)) return wanted;
  const nearer = (a: number, b: number) => Math.cos(b - wanted) - Math.cos(a - wanted);
  const angles = [facing];
  for (let turn = step; turn <= Math.PI + step; turn += step)
    angles.push(...[facing + turn, facing - turn].sort(nearer));
  return angles.find((angle) => !hidden(head, angle, line)) ?? wanted;
}

export function lampHides(head: Point3, azimuth: number, line: Sightline): boolean {
  const lens = lensAt(head, azimuth, line);
  return lampBoxes.some((one) => crosses(head, lens, one));
}

const ramp = (share: number) => {
  const part = Math.min(1, Math.max(0, share));
  return part * part * (3 - 2 * part);
};

// how much flatter the camera looks to see under a lamp that covers the head
export function duck(head: Point3, azimuth: number, { y, polar, distance }: Sightline): number {
  const flat = distance * Math.sin(polar);
  // of the line from the head to the lens
  const elevation = Math.atan2(y + distance * Math.cos(polar) - head.y, flat);
  let down = 0;
  for (const lamp of lamps) {
    const [x, z] = [lamp.x - head.x, lamp.z - head.z];
    const along = x * Math.sin(azimuth) + z * Math.cos(azimuth);
    const across = Math.abs(x * Math.cos(azimuth) - z * Math.sin(azimuth));
    const reach = lamp.radius + skull / 2;
    const top = lamp.height < high ? skull / 2 : crown;
    const under = Math.atan2(lamp.height - 0.02 - head.y - top, along + reach);
    // further off than this the camera looks over the lamp, or stands before it
    const over = reach + (lamp.height + 0.22 - head.y + skull / 2) / Math.tan(elevation);
    const clear = Math.min(over, reach + flat);
    const weight = ramp((clear - along) / beside) * ramp((reach - across) / beside);
    down = Math.max(down, Math.max(0, elevation - under) * weight);
  }
  return down;
}
