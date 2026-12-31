import { Points, type ShaderMaterial } from 'three';
import { unpack, type Packed } from '../../scene/packed';
import { drawCount, drawSteps } from './cloud';

const order = 5; // after the dark bodies and the glass

// a cloud on the page, a far zoom draws only its first points
export class DotPoints {
  readonly object: Points;
  readonly #steps: Uint32Array;

  constructor(cloud: Packed, material: ShaderMaterial) {
    this.#steps = drawSteps(
      cloud.attributes.find((one) => one.name === 'look')!.array as Uint8Array,
    );
    this.object = new Points(unpack(cloud), material);
    this.object.frustumCulled = false;
    this.object.renderOrder = order;
  }

  zoom(zoom: number): void {
    this.object.geometry.setDrawRange(0, drawCount(this.#steps, zoom));
  }

  dispose(): void {
    this.object.removeFromParent();
    this.object.geometry.dispose();
  }
}
