import { Box3, Vector3 } from 'three';
import { pieces } from '../floor/pieces';
import type { Figure } from '../sim/shapes';

const personWidth = 0.6;
const height = { standing: 1.75, seated: 1.35 };
const deskTop = { from: 0.72, to: 0.76, depth: 0.8 };

export function personBox({ x, y, z, seated }: Figure): Box3 {
  const top = height.standing + (height.seated - height.standing) * seated;
  const half = personWidth / 2;
  return new Box3(new Vector3(x - half, y, z - half), new Vector3(x + half, y + top, z + half));
}

export function deskBox(id: string): Box3 | null {
  const desk = pieces.find((piece) => piece.kind === 'desk' && piece.id === id);
  if (desk?.kind !== 'desk') return null;
  const [sin, cos] = [Math.abs(Math.sin(desk.yaw)), Math.abs(Math.cos(desk.yaw))];
  const across = cos * desk.width + sin * deskTop.depth;
  const along = sin * desk.width + cos * deskTop.depth;
  return new Box3(
    new Vector3(desk.x - across / 2, deskTop.from, desk.z - along / 2),
    new Vector3(desk.x + across / 2, deskTop.to, desk.z + along / 2),
  );
}
