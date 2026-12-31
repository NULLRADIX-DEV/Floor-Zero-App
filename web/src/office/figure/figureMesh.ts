import { Bone, Group, Matrix4, Skeleton, SkinnedMesh, Sphere, Vector3, type Material } from 'three';
import { unpack } from '../scene/packed';
import type { FigureParts } from '../scene/workshop';
import type { Figure } from '../sim/shapes';
import { eachTurn, Joint } from './pose';
import { bones, scaleOf } from './skeleton';

// wide enough for every pose, so that the vertices never have to be asked
const reach = new Sphere(new Vector3(0, 1.1, 0), 1.4);

export class FigureMesh {
  readonly object = new Group();
  readonly bones: readonly Bone[];
  readonly #mesh: SkinnedMesh;
  #sized: string | null = null;
  // kept, a new one in every frame would be garbage
  readonly #turn = (bone: number, x: number, y: number, z: number) =>
    void this.bones[bone]!.rotation.set(x, y, z);

  constructor(parts: FigureParts, material: Material) {
    this.bones = bones.map(({ name, x, y, z }) => {
      const joint = new Bone();
      joint.name = name;
      joint.position.set(x, y, z);
      joint.rotation.order = 'YXZ';
      return joint;
    });
    bones.forEach(({ parent }, index) =>
      (this.bones[parent] ?? this.object).add(this.bones[index]!),
    );
    this.#mesh = new SkinnedMesh(unpack(parts.body), material);
    this.#mesh.boundingSphere = reach.clone();
    this.#mesh.castShadow = this.#mesh.receiveShadow = true;
    // the places of the vertices are counted from their bone
    const still = bones.map(() => new Matrix4());
    this.#mesh.bind(new Skeleton([...this.bones], still), new Matrix4());
    this.object.add(this.#mesh);
  }

  place(figure: Figure): void {
    this.object.position.set(figure.x, figure.y, figure.z);
    this.object.rotation.y = figure.yaw;
    if (figure.id !== this.#sized) {
      this.#sized = figure.id;
      this.object.scale.setScalar(scaleOf(figure.id));
    }
    this.bones[0]!.position.y = bones[0]!.y + figure.pose[Joint.height]!;
    eachTurn(figure.pose, this.#turn);
  }

  dispose(): void {
    this.object.removeFromParent();
    this.#mesh.geometry.dispose();
    this.#mesh.skeleton.dispose();
  }
}
