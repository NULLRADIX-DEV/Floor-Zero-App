import type { Room } from '../floor/shapes';
import type { ViewId } from '../office';
import type { Figure } from '../sim/shapes';

export interface World {
  x: number;
  y: number;
  z: number;
}

export type Project = (point: World) => { x: number; y: number; depth: number };

export const inSight = ({ depth }: { depth: number }) => depth < 1;

const above = { seated: 1.5, standing: 1.98 };

// just over the head, sitting down moves it evenly
export const overHead = ({ x, z, seated }: Pick<Figure, 'x' | 'z' | 'seated'>): World => ({
  x,
  y: above.standing + (above.seated - above.standing) * seated,
  z,
});

export const headOf = (figure: Pick<Figure, 'x' | 'z' | 'seated'>, project: Project) =>
  project(overHead(figure));

export function roomCorner({ left, back, front }: Room, project: Project, view: ViewId) {
  const x = left + 0.3;
  if (view === 'solid') return project({ x, y: 0, z: front - 0.15 });
  // the rooms at the outer wall are named above it
  return project(back === 0 ? { x, y: 2.95, z: 0 } : { x, y: 0, z: back + 0.75 });
}
