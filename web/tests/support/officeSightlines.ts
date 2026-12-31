import { Box3, Euler, Matrix4, Ray, Vector3 } from 'three';
import { pieces, type Piece } from '../../src/office/floor/pieces';
import type { Part } from '../../src/office/scene/kit';
import { furnish, installed } from '../../src/office/scene/workshop';

// what is drawn solid of one piece of furniture, ready for rays
interface Solid {
  piece: Piece;
  box: Box3;
  corners: Vector3[]; // three for every triangle
}

function cornersOf(part: Part, place: Matrix4): Vector3[] {
  return part.meshes.flatMap(({ finish, geometry }) => {
    if (finish === 'glass') return [];
    const { array } = geometry.attributes.find((attribute) => attribute.name === 'position')!;
    return Array.from(geometry.index!, (at) =>
      new Vector3(array[at * 3], array[at * 3 + 1], array[at * 3 + 2]).applyMatrix4(place),
    );
  });
}

function solidOf(piece: Piece, builders: ReturnType<typeof installed>): Solid {
  const { standing, movable } = furnish([piece], builders);
  const corners = movable.length
    ? movable.flatMap(({ part, x, y, z, yaw }) => {
        const turn = new Matrix4().makeRotationFromEuler(new Euler(0, yaw, 0));
        return cornersOf(part, turn.setPosition(x, y, z));
      })
    : cornersOf(standing, new Matrix4());
  return { piece, corners, box: new Box3().setFromPoints(corners) };
}

const builders = installed();
const solids = pieces.map((piece) => solidOf(piece, builders));

function blocked(ray: Ray, far: number, { box, corners }: Solid): boolean {
  if (!ray.intersectsBox(box)) return false;
  const at = new Vector3();
  for (let index = 0; index < corners.length; index += 3) {
    const [a, b, c] = [corners[index]!, corners[index + 1]!, corners[index + 2]!];
    if (ray.intersectTriangle(a, b, c, false, at) && at.distanceTo(ray.origin) < far) return true;
  }
  return false;
}

const skull = 0.11;

// points over the face of a head as the lens sees it
function headPoints(head: Vector3, lens: Vector3): Vector3[] {
  const towards = lens.clone().sub(head).normalize();
  const across = new Vector3(0, 1, 0).cross(towards).normalize();
  const up = towards.clone().cross(across);
  const around = Array.from({ length: 8 }, (_, index) => (index * Math.PI) / 4);
  return [
    head.clone(),
    ...around.map((angle) =>
      head
        .clone()
        .addScaledVector(across, Math.cos(angle) * skull)
        .addScaledVector(up, Math.sin(angle) * skull),
    ),
  ];
}

// the share of a head that the drawn furniture leaves to be seen from the lens
export function seenShare(
  head: { x: number; y: number; z: number },
  lens: { x: number; y: number; z: number },
  drawn: (piece: Piece) => boolean = () => true,
): number {
  const eye = new Vector3(lens.x, lens.y, lens.z);
  const points = headPoints(new Vector3(head.x, head.y, head.z), eye);
  const standing = solids.filter(({ piece }) => drawn(piece));
  const free = points.filter((point) => {
    const far = point.distanceTo(eye);
    const ray = new Ray(point, eye.clone().sub(point).divideScalar(far));
    return !standing.some((solid) => blocked(ray, far, solid));
  });
  return free.length / points.length;
}
