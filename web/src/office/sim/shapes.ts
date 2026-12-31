import type { Pose } from '../figure/poseId';
import type { Spot } from '../floor/shapes';
import type { FigureLook } from '../state';

export interface Figure {
  readonly id: string;
  readonly look: FigureLook;
  readonly x: number;
  readonly y: number;
  readonly z: number;
  readonly yaw: number;
  readonly pose: Pose;
  readonly seated: number; // 0 stands, 1 sits
  readonly speed: number; // metres per second
  readonly spot: Spot | null; // where it rests, null on the way
  readonly awake: number; // brightness in the dotted view: 1 works, 0.62 free
  readonly hand: boolean;
  readonly speech: string;
}

export interface Chair {
  readonly id: string; // id of the seat
  readonly x: number;
  readonly z: number;
  readonly yaw: number;
}

export interface Counts {
  working: number;
  waiting: number;
  archive: number;
  pause: number;
}

// what drawing may see of the simulation
export interface Company {
  readonly figures: readonly Figure[];
  readonly chairs: readonly Chair[];
  readonly active: ReadonlySet<string>; // desks whose screen and lamp are on
  figure(id: string): Figure | null;
  counts(): Counts;
}
