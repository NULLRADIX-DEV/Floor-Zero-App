import type { OfficeMoment, OfficeState } from './state';

export type ViewId = 'solid' | 'dots';
export type Place =
  | { level: 'overview' }
  | { level: 'floor' }
  | { level: 'room'; room: string }
  | { level: 'person'; person: string }
  | { level: 'walk' };
export type Gesture = 'wave' | 'dance';

export interface Edges {
  top: number;
  right: number;
  bottom: number;
  left: number;
}

export type Target = { kind: 'person' | 'desk'; id: string };

export interface OfficeKey {
  key: string; // KeyboardEvent.key, letters in lower case
  name: string;
  hold?: boolean; // runs on the way down and on the way up
  run(down: boolean): void;
}

export interface OfficeEvents {
  ready(): void; // first full picture stands
  failed(): void; // no WebGL or lost for good
  picked(target: Target): void;
  moved(place: Place): void;
  viewed(id: ViewId): void; // the office changed the view itself
  steered(): void; // the camera was taken from its place by hand
  nearby(person: string | null): void; // somebody to talk to while walking
}

export interface OfficeStart {
  view: ViewId;
  motion: boolean;
  streams: boolean;
  now: () => Date;
}

export interface Office {
  readonly keys: readonly OfficeKey[];
  update(state: OfficeState): void;
  tell(moment: OfficeMoment): void;
  say(person: string, text: string): void;
  go(place: Place): void;
  view(id: ViewId): void;
  act(gesture: Gesture): void;
  streams(on: boolean): void;
  motion(on: boolean): void;
  cover(edges: Edges): void; // what the menus hide
  where(target: Target): DOMRect | null; // id is the person's id for both kinds
  pause(resting: boolean): void;
  destroy(): void;
}

export type MountOffice = (host: HTMLElement, events: OfficeEvents, start: OfficeStart) => Office;
