import { pieces, type Piece } from '../floor/pieces';
import type { Target } from '../office';
import type { Company } from '../sim/shapes';
import type { OfficeCamera } from './camera';
import type { ScreenPoint } from './projection';

const deskTop = 0.73;
const deskDepth = 0.8;

const desks = pieces.filter((piece): piece is Extract<Piece, { kind: 'desk' }> => {
  return piece.kind === 'desk';
});

export type Pickable = Pick<Company, 'figures'> & {
  deskOf(person: string): string | null;
};

// the person within reach of the pointer, else the owner of the desk under it
export function pick(
  camera: OfficeCamera,
  company: Pickable,
  at: ScreenPoint,
  reach: number,
): Target | null {
  let nearest = reach;
  let person: string | null = null;
  for (const { id, x, z, seated } of company.figures) {
    const seen = camera.project({ x, y: seated > 0.5 ? 0.95 : 1.1, z });
    const away = Math.hypot(seen.x - at.x, (seen.y - at.y) * 0.6);
    if (away < nearest && seen.depth < 1) [nearest, person] = [away, id];
  }
  if (person !== null) return { kind: 'person', id: person };

  const point = camera.floorAt(at.x, at.y, deskTop);
  const desk = point && desks.find((desk) => covers(desk, point.x - desk.x, point.z - desk.z));
  const owner = desk && company.figures.find(({ id }) => company.deskOf(id) === desk.id);
  return owner ? { kind: 'desk', id: owner.id } : null;
}

export function covers(
  { yaw, width }: { yaw: number; width: number },
  x: number,
  z: number,
): boolean {
  const along = x * Math.cos(yaw) - z * Math.sin(yaw);
  const across = x * Math.sin(yaw) + z * Math.cos(yaw);
  return Math.abs(along) <= width / 2 && Math.abs(across) <= deskDepth / 2;
}
