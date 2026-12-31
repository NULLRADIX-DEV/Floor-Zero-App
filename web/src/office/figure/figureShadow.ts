import { CircleGeometry, InstancedMesh, Matrix4, ShaderMaterial } from 'three';
import type { Figure } from '../sim/shapes';

const radius = 0.36;
const overFloor = 0.012;

const vertexShader = /* glsl */ `
varying vec2 vAt;
void main() {
  vAt = uv - .5;
  gl_Position = projectionMatrix * modelViewMatrix * instanceMatrix * vec4(position, 1.);
}`;

const fragmentShader = /* glsl */ `
uniform float fade;
varying vec2 vAt;
void main() {
  gl_FragColor = vec4(0., 0., 0., .62 * fade * smoothstep(.5, .08, length(vAt)));
}`;

// the soft spot under every figure
export class FigureShadows {
  readonly object: InstancedMesh;
  readonly #spot = new Matrix4();

  constructor(most: number) {
    const circle = new CircleGeometry(radius, 20).rotateX(-Math.PI / 2);
    const material = new ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: { fade: { value: 1 } }, // the dotted view takes the spots away
      vertexShader,
      fragmentShader,
    });
    this.object = new InstancedMesh(circle, material, most);
    this.object.count = 0;
    this.object.name = 'footShadows';
    this.object.frustumCulled = false;
    this.object.renderOrder = 1;
  }

  place(figures: readonly Figure[]): void {
    this.object.count = Math.min(figures.length, this.object.instanceMatrix.count);
    for (let index = 0; index < this.object.count; index += 1) {
      const { x, z } = figures[index]!;
      this.object.setMatrixAt(index, this.#spot.makeTranslation(x, overFloor, z));
    }
    this.object.instanceMatrix.needsUpdate = true;
  }

  dispose(): void {
    this.object.removeFromParent();
    this.object.geometry.dispose();
    (this.object.material as ShaderMaterial).dispose();
    this.object.dispose();
  }
}
