import type { ActivityKind } from '../api/types.gen';

export type StageTarget = { kind: 'person' | 'desk'; id: string };
export interface StagePerson {
  id: string;
  name: string;
  role: string;
  activity: ActivityKind;
  doing: string;
}
export interface Cover {
  top: number;
  right: number;
  bottom: number;
  left: number;
}
export interface Stage {
  update(people: readonly StagePerson[]): void;
  cover(edges: Cover): void; // what the menus hide
  look(target: StageTarget | null): void;
  where(target: StageTarget): DOMRect | null; // null while not visible
  pause(resting: boolean): void;
  destroy(): void;
}
export type MountStage = (host: HTMLElement, picked: (target: StageTarget) => void) => Stage;
export const leastFree = 200; // pixels between the menus, below that nothing is seen
