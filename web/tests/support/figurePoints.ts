import { Bone, Vector3 } from 'three';
import { eachTurn, Joint, poseSize, type PoseOf } from '../../src/office/figure/pose';
import type { Pose } from '../../src/office/figure/poseId';
import { bones } from '../../src/office/figure/skeleton';

const rig = bones.map((bone) => {
  const joint = new Bone();
  joint.position.set(bone.x, bone.y, bone.z);
  joint.rotation.order = 'YXZ';
  return joint;
});
bones.forEach((bone, index) => rig[bone.parent]?.add(rig[index]!));

export function poseAt(pose: PoseOf, time: number, seed: number): Pose {
  const out = new Float32Array(poseSize);
  pose(out, time, seed);
  return out;
}

// reads points of the posed skeleton, the figure stands at the origin and faces +z
export function posed(pose: Pose): (bone: string, x?: number, y?: number, z?: number) => Vector3 {
  eachTurn(pose, (index, x, y, z) => rig[index]!.rotation.set(x, y, z));
  rig[0]!.position.y = bones[0]!.y + pose[Joint.height]!;
  rig[0]!.updateMatrixWorld(true);
  return (name, x = 0, y = 0, z = 0) =>
    rig[bones.findIndex((bone) => bone.name === name)]!.localToWorld(new Vector3(x, y, z));
}
