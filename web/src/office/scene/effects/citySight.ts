import { eyeOf } from '../../camera/projection';
import { ease } from '../../figure/ease';
import type { Lens } from '../../views/view';
import { plot, type House, type Side } from './cityHouses';

type Spot = readonly [number, number];

const outward: Record<Side, Spot> = {
  back: [0, -1],
  left: [-1, 0],
  front: [0, 1],
  right: [1, 0],
};
const corners: readonly Spot[] = [
  [0, 0],
  [plot.width, 0],
  [0, plot.depth],
  [plot.width, plot.depth],
];
// height of the lettering, the lowest thing to be seen
const ground = -0.36;
// metres a house fades over before it gets in the way
const margin = 7;

// a side starts to show just past where the usual camera and the rooms have it
const from: Record<Side, number> = { back: -0.8, front: -0.8, left: -0.47, right: -0.47 };
const fade = 0.5;

// 1 for a side far from the camera or abeam, 0 for one well on the camera's side
function beyond(side: Side, azimuth: number): number {
  const [x, z] = outward[side];
  const far = -x * Math.sin(azimuth) - z * Math.cos(azimuth);
  return ease(from[side], from[side] + fade, far);
}

const along = ([x, z]: Spot, [ax, az]: Spot) => x * ax + z * az;

// what lies between eye and office, seen from above, measured along each telling axis
function sight(eye: Spot) {
  const axes: Spot[] = [
    [1, 0],
    [0, 1],
    ...corners.map(([x, z]): Spot => {
      const length = Math.hypot(x - eye[0], z - eye[1]) || 1;
      return [(eye[1] - z) / length, (x - eye[0]) / length];
    }),
  ];
  return axes.map((axis) => {
    const reach = [eye, ...corners].map((point) => along(point, axis));
    return { axis, from: Math.min(...reach), to: Math.max(...reach) };
  });
}

// metres between a house and that
function gap(house: House, spans: ReturnType<typeof sight>): number {
  let widest = -Infinity;
  for (const { axis, from, to } of spans) {
    const middle = along([house.x, house.z], axis);
    const half = (Math.abs(axis[0]) * house.width + Math.abs(axis[1]) * house.depth) / 2;
    widest = Math.max(widest, middle - half - to, from - middle - half);
  }
  return widest;
}

// how much of each house is there, none ever stands in front of the office
export function presenceFrom(lens: Lens): (house: House) => number {
  const eye = eyeOf(lens);
  const spans = sight([eye.x, eye.z]);
  return (house) => {
    let shown = 1;
    for (const side of house.sides) shown *= beyond(side, lens.azimuth);
    // what ends below the ground can stand in front of nothing
    if (house.top < ground) return shown;
    return shown && shown * ease(0, margin, gap(house, spans));
  };
}

export interface Shown {
  house: House;
  shown: number;
}

// whole ones nearest first to save work, fading ones over them from the back
export function drawOrder(houses: readonly House[], lens: Lens): Shown[] {
  const eye = eyeOf(lens);
  const range = ({ house }: Shown) => Math.hypot(house.x - eye.x, house.z - eye.z);
  const presence = presenceFrom(lens);
  const seen = houses
    .map((house) => ({ house, shown: presence(house) }))
    .filter(({ shown }) => shown > 0);
  const whole = seen.filter(({ shown }) => shown === 1);
  const fading = seen.filter(({ shown }) => shown < 1);
  return [
    ...whole.sort((a, b) => range(a) - range(b)),
    ...fading.sort((a, b) => range(b) - range(a)),
  ];
}
