import { LineSegments, Mesh, type Material } from 'three';
import type { Finish, Part } from './kit';
import type { Materials } from './materials';
import { unpack } from './packed';

const order = { lines: 2, glass: 3, cones: 4 } as const;
const unlit = (finish: Finish) => finish === 'glass' || finish === 'glow';

export interface PartObjects {
  solids: Mesh[];
  lines: LineSegments | null;
  cones: Mesh | null;
}

// keep names the attributes the page still reads after the upload
export function partObjects(
  part: Part,
  materials: Materials,
  depth: Material,
  keep: readonly string[] = [],
): PartObjects {
  const solids = part.meshes.map(({ finish, small, geometry }) => {
    const mesh = new Mesh(unpack(geometry, keep), materials[finish]);
    mesh.castShadow = !small && !unlit(finish);
    mesh.receiveShadow = !unlit(finish);
    mesh.customDepthMaterial = depth;
    if (finish === 'glass') mesh.renderOrder = order.glass;
    return mesh;
  });
  let lines: LineSegments | null = null;
  if (part.lines) {
    lines = new LineSegments(unpack(part.lines, keep), materials.line);
    lines.renderOrder = order.lines;
  }
  let cones: Mesh | null = null;
  if (part.cones) {
    cones = new Mesh(unpack(part.cones.geometry, ['on']), materials.cone);
    cones.renderOrder = order.cones;
  }
  return { solids, lines, cones };
}

export const listed = ({ solids, lines, cones }: PartObjects) =>
  [...solids, lines, cones].filter((object) => object !== null);
