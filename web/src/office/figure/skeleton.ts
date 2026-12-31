import { between, randomOf } from '../random';

// parent is an index into bones, the place is relative to it, figures face +z and left is +x
export interface Bone {
  readonly name: string;
  readonly parent: number;
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

const bone = (name: string, parent: number, x: number, y: number, z: number): Bone => ({
  name,
  parent,
  x,
  y,
  z,
});

export const bones: readonly Bone[] = Object.freeze([
  bone('pelvis', -1, 0, 0.93, 0),
  bone('chest', 0, 0, 0.13, 0),
  bone('head', 1, 0, 0.43, -0.005),
  bone('armLeft', 1, 0.168, 0.312, 0),
  bone('foreLeft', 3, 0, -0.275, 0),
  bone('armRight', 1, -0.168, 0.312, 0),
  bone('foreRight', 5, 0, -0.275, 0),
  bone('thighLeft', 0, 0.092, -0.02, 0),
  bone('shinLeft', 7, 0, -0.425, 0),
  bone('thighRight', 0, -0.092, -0.02, 0),
  bone('shinRight', 9, 0, -0.425, 0),
  bone('footLeft', 8, 0, -0.4, 0),
  bone('footRight', 10, 0, -0.4, 0),
]);

export const scaleOf = (id: string): number => between(randomOf(`scale:${id}`), 0.972, 1.028);
