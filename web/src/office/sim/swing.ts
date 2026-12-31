import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import { ease } from '../figure/ease';
import { softlyTipped } from '../figure/sole';
import { wrap } from './angle';
import type { Clearance } from './clearance';
import type { Stand } from './guide';

const { min, max, hypot } = Math;

const lift = 0.055; // metres
const widest = 0.25; // metres a step swings out at most
const full = 0.25; // metres of the first step that is lifted all the way

// x, z, yaw, height, pitch
export const parts = [0, 1, 2, 3, 4] as const;
export type Values = [x: number, z: number, yaw: number, height: number, pitch: number];

export const values = (): Values => [0, 0, 0, 0, 0];
export const spring = (): Spring => ({ value: 0, speed: 0 });

// 0 before from, 1 after to, starts and ends without a jolt
const smooth = (from: number, to: number, value: number): number => {
  const part = min(1, max(0, (value - from) / (to - from)));
  return part ** 3 * (10 - 15 * part + 6 * part ** 2);
};

// how much of the detour is gone at this part of the way
export const bulge = (part: number): number => 4 * part * (1 - part);

// what is left of a push at the start, dies out over the way
const carried = (part: number): number => part * (1 - part) ** 3 * (1 + 3 * part);

// one step of a foot on its own, from where it is to where it belongs
export class Swing {
  readonly to: Stand = { x: 0, z: 0, yaw: 0 };
  gone = 0;
  private readonly from: Stand = { x: 0, z: 0, yaw: 0 };
  private readonly start = values();
  private readonly push = values(); // its speed at the start
  private readonly aims = [spring(), spring(), spring()] as const; // of the way to the goal
  private readonly detour = spring(); // metres its middle swings out, to the left above 0
  private stepped = true; // from the floor, not out of the air
  private takes = 0;

  constructor(private readonly scale: number) {}

  begin(now: Values, speed: Values, planted: boolean): void {
    for (const part of parts) {
      this.start[part] = now[part];
      this.push[part] = speed[part];
    }
    [this.from.x, this.from.z, this.from.yaw] = now;
    this.stepped = planted;
    this.gone = 0;
  }

  // seconds: what a whole step takes, a foot in the air needs less for a short way
  time(seconds: number): void {
    const { from, to } = this;
    const way = hypot(to.x - from.x, to.z - from.z, this.start[3]);
    this.takes = this.stepped ? seconds : min(seconds, pace.stepCaught + way / pace.stepReach);
  }

  get left(): number {
    return this.takes * (1 - this.gone);
  }

  pass(seconds: number): void {
    this.gone = min(1, this.gone + seconds / this.takes);
  }

  // a goal that changes on the way is followed softly, at the start it is taken as it is
  headFor(goal: Stand, seconds: number): void {
    const { to, aims } = this;
    const near = seconds === 0 ? this.from.yaw : to.yaw;
    const wanted = [goal.x, goal.z, near + wrap(goal.yaw - near)] as const;
    aims.forEach((aim, part) => {
      if (seconds === 0) settle(aim, wanted[part]!);
      else pull(aim, wanted[part]!, pace.stepRate, seconds);
    });
    [to.x, to.z, to.yaw] = [aims[0].value, aims[1].value, aims[2].value];
  }

  // the shorter way round the other shoe, until the foot is on its way
  goRound(clearance: Clearance, seconds: number): void {
    const { from, to, detour } = this;
    let aside = detour.value;
    if (this.gone < 0.35) {
      const left = clearance.detour(from, to, 1);
      const right = clearance.detour(from, to, -1);
      aside = left < right ? min(widest, left) : -min(widest, right);
    }
    if (seconds === 0) settle(detour, aside);
    else pull(detour, aside, pace.stepRate, seconds);
  }

  at(out: Values): void {
    const { from, to, gone, start } = this;
    const [x, z] = [to.x - from.x, to.z - from.z];
    const length = hypot(x, z);
    const part = smooth(0.04, 0.96, gone);
    const aside = (this.detour.value * bulge(part)) / (length || 1);
    out[0] = from.x + x * part + z * aside;
    out[1] = from.z + z * part - x * aside;
    out[2] = from.yaw + (to.yaw - from.yaw) * part;

    const share = min(1, length / full);
    const heelUp = 0.35 * ease(0, 0.4, gone) * ease(0.8, 0.4, gone);
    const toeUp = 0.14 * ease(0.5, 0.8, gone) * ease(1, 0.8, gone);
    out[4] = start[4] * (1 - smooth(0, 0.6, gone)) + share * (heelUp - toeUp);

    const least = this.stepped ? 0.45 : 0;
    const high = smooth(0, 0.45, gone) * smooth(1, 0.5, gone);
    const over = start[3] - softlyTipped(start[4]) * this.scale;
    out[3] =
      softlyTipped(out[4]) * this.scale +
      lift * (least + (1 - least) * share) * high +
      over * (1 - smooth(0, 0.9, gone));
    for (const each of parts) out[each] += this.push[each] * this.takes * carried(gone);
  }
}
