import { PerspectiveCamera } from 'three';
import { buildBody } from '../../src/office/figure/body/body';
import { poseSize } from '../../src/office/figure/pose';
import { pieces } from '../../src/office/floor/pieces';
import type { PieceBuilder } from '../../src/office/scene/kit';
import { furnish, type Builders } from '../../src/office/scene/workshop';
import type { Workshop } from '../../src/office/scene/workshopClient';
import type { Figure } from '../../src/office/sim/shapes';
import type { FigureLook } from '../../src/office/state';

export const look: FigureLook = {
  hair: 'short',
  hairTone: 0.2,
  skin: 0.7,
  cloth: 0.5,
  width: 1,
  top: 'shirt',
  extra: 'none',
};

const desk: PieceBuilder<'desk'> = (kit, piece) => {
  kit.box(0, 0.72, 0, piece.width, 0.04, 0.74, 0.5);
  kit.screen('editor', 0, 1.1, 0.1, 0.6, 0.36, { owner: piece.id, yaw: Math.PI });
  kit.cone(0, 1.3, 0, 0.05, 0.4, 0.5);
  kit.light({ x: 0, z: 0, radius: 0.85, strength: 0.92, channel: 'lamp', owner: piece.id });
};

const chair: PieceBuilder<'chair'> = (kit, piece) => {
  kit.box(0, 0, 0, 0.5, 0.5, 0.5, piece.tone);
};

const bag: PieceBuilder<'bag'> = (kit) => {
  kit.box(0, -1, 0, 0.3, 1, 0.3, 0.3);
};

export const testBuilders: Builders = { desk, chair, bag };

// the workshop on the page, with furniture of its own
export const workshopOf = (builders: Builders): Workshop =>
  ({
    office: async () => furnish(pieces, builders),
    figure: async (figureLook: FigureLook, key: string) => ({ body: buildBody(figureLook, key) }),
  }) as unknown as Workshop;

export const figureOf = (id: string, x: number, z: number, over: Partial<Figure> = {}): Figure => ({
  id,
  look,
  x,
  y: 0,
  z,
  yaw: 0,
  pose: new Float32Array(poseSize),
  seated: 0,
  speed: 0,
  spot: null,
  awake: 1,
  hand: false,
  speech: '',
  ...over,
});

// sees the whole floor
export function overviewCamera(): PerspectiveCamera {
  const camera = new PerspectiveCamera(26, 16 / 9, 1, 260);
  camera.position.set(45, 55, 62);
  camera.lookAt(17, 0, 15);
  camera.updateMatrixWorld();
  return camera;
}
