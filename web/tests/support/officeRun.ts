import { Joint, poseSize } from '../../src/office/figure/pose';
import { footprintsOf, type Footprint } from '../../src/office/floor/footprints';
import { pieces } from '../../src/office/floor/pieces';
import type { Figure } from '../../src/office/sim/shapes';
import { Sim } from '../../src/office/sim/sim';
import { standardLook } from '../../src/office/figure/look';
import type { OfficePerson, OfficeState } from '../../src/office/state';

export const frame = 1 / 60;
export const start = 1_800_000_000_000;

export const stateOf = (...people: OfficePerson[]): OfficeState => ({
  people,
  ceo: standardLook('ceo', 'ceo'),
  plan: null,
  doneToday: 0,
  needsYou: 0,
});

// an office and its clock
export function office(motion = true) {
  const sim = new Sim({ now: start, motion });
  let now = start;
  return {
    sim,
    get now() {
      return now;
    },
    set(...people: OfficePerson[]): void {
      sim.set(stateOf(...people));
    },
    run(seconds: number, each: () => void = () => {}): void {
      for (let step = Math.round(seconds / frame); step > 0; step -= 1) {
        now += frame * 1000;
        sim.step(frame, now);
        each();
      }
    },
    figure: (id: string): Figure => sim.figure(id)!,
  };
}

interface Seen {
  x: number;
  y: number;
  z: number;
  yaw: number;
  pose: Float32Array;
  rate: Float32Array;
  frames: number;
}

// solved from where the shoes stand, so they answer to the floor and not to a pose
const legJoints = new Set<number>(
  Object.entries(Joint)
    .filter(([name]) => /^(height|thigh|knee|leg|twist|ankle)/.test(name))
    .map(([, joint]) => joint),
);

// the largest change of any figure from one frame to the next, per second
export function jumpWatch(figures: readonly Figure[]) {
  const seen = new Map<string, Seen>();
  const largest = { speed: 0, ceoSpeed: 0, turn: 0, rise: 0, joint: 0, leg: 0 };
  const look = () => {
    for (const figure of figures) {
      const before = seen.get(figure.id);
      if (!before) {
        const { x, y, z, yaw } = figure;
        const pose = Float32Array.from(figure.pose);
        seen.set(figure.id, {
          x,
          y,
          z,
          yaw,
          pose,
          rate: new Float32Array(poseSize),
          frames: 0,
        });
        continue;
      }
      const speed = Math.hypot(figure.x - before.x, figure.z - before.z) / frame;
      if (figure.id === 'ceo') largest.ceoSpeed = Math.max(largest.ceoSpeed, speed);
      else largest.speed = Math.max(largest.speed, speed);
      const turn = Math.atan2(Math.sin(figure.yaw - before.yaw), Math.cos(figure.yaw - before.yaw));
      largest.turn = Math.max(largest.turn, Math.abs(turn) / frame);
      largest.rise = Math.max(largest.rise, Math.abs(figure.y - before.y) / frame);
      for (let joint = 0; joint < poseSize; joint += 1) {
        const rate = (figure.pose[joint]! - before.pose[joint]!) / frame;
        const part = legJoints.has(joint) ? 'leg' : 'joint';
        if (before.frames > 0)
          largest[part] = Math.max(largest[part], Math.abs(rate - before.rate[joint]!));
        before.rate[joint] = rate;
        before.pose[joint] = figure.pose[joint]!;
      }
      before.x = figure.x;
      before.y = figure.y;
      before.z = figure.z;
      before.yaw = figure.yaw;
      before.frames += 1;
    }
  };
  return { largest, look };
}

const inside = ({ x, z, width, depth, yaw }: Footprint, atX: number, atZ: number): boolean => {
  const [u, v] = [atX - x, atZ - z];
  const [cos, sin] = [Math.cos(yaw), Math.sin(yaw)];
  return Math.abs(u * cos - v * sin) < width / 2 && Math.abs(u * sin + v * cos) < depth / 2;
};

const prints = pieces.map((piece) => ({ piece, prints: footprintsOf(piece) }));

// what a resting figure stands in, its own seat aside
export function standsIn(figure: Figure): string | null {
  const found = prints.find(({ piece, prints }) => {
    const own = figure.seated === 1 && (piece.kind === 'chair' || piece.kind === 'sofa');
    return !own && prints.some((print) => inside(print, figure.x, figure.z));
  });
  return found ? found.piece.kind : null;
}
