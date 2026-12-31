import type { Room } from '../floor/shapes';
import type { ViewId } from '../office';
import type { Company } from '../sim/shapes';

export interface Lens {
  x: number;
  y: number;
  z: number;
  distance: number;
  azimuth: number;
  polar: number;
  spread: number; // tangent of half the height
}

export interface Frame {
  company: Company;
  lens: Lens;
  time: number; // seconds since the start
  seconds: number;
  motion: boolean;
  width: number; // css pixels
  height: number;
  ratio: number; // device ratio
  zoom: number; // css pixels per metre in the middle
  pointer: { x: number; y: number } | null;
  room: Room | null;
  hovered: string | null;
}

export interface OfficeView {
  readonly id: ViewId;
  readonly ready: Promise<void>;
  readonly spread: number; // tangent of 13 degrees solid, of 0.4 degrees dots
  share(part: number): void; // 0 gone, 1 alone
  step(frame: Frame): void;
  destroy(): void;
  burst?(person: string): void; // a message reached somebody
  news?(): boolean; // true once when the picture has something late to show
}
