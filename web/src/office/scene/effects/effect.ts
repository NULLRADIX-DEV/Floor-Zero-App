import type { Material, Mesh, Object3D } from 'three';
import type { PoseId } from '../../figure/poseId';
import type { Company } from '../../sim/shapes';
import type { Frame } from '../../views/view';

export interface Effect {
  readonly object: Object3D;
  step(frame: Frame): void;
  destroy(): void;
}

export function countAt(company: Company, pose: PoseId): number {
  let count = 0;
  for (const figure of company.figures) if (figure.spot?.pose === pose) count += 1;
  return count;
}

export function free(object: Object3D): void {
  object.traverse((one) => {
    const { geometry, material } = one as Mesh;
    geometry?.dispose();
    (material as Material | undefined)?.dispose();
  });
  object.removeFromParent();
}
