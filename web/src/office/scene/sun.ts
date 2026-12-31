import { Color, DirectionalLight, HemisphereLight, SRGBColorSpace, type Object3D } from 'three';
import type { Daylight } from './effects/daylight';

const shadowSize = 2048;
const moonHeight = 27;

const tinted = (value: number, lift: number) =>
  new Color().setRGB(value, value, value + lift, SRGBColorSpace);

// the three lights of the office
export class Sun {
  readonly #sky = new HemisphereLight(tinted(244 / 255, 4 / 255), tinted(58 / 255, 6 / 255), 0.42);
  readonly #moon = new DirectionalLight(tinted(246 / 255, 5 / 255));
  readonly #fill = new DirectionalLight(tinted(246 / 255, 5 / 255));
  readonly objects: readonly Object3D[] = [this.#sky, this.#moon, this.#moon.target, this.#fill];

  constructor() {
    const moon = this.#moon;
    moon.target.position.set(17, 0, 16);
    moon.castShadow = true;
    moon.shadow.mapSize.setScalar(shadowSize);
    moon.shadow.bias = -0.0006;
    moon.shadow.normalBias = 0.025;
    moon.shadow.radius = 2.5;
    Object.assign(moon.shadow.camera, {
      left: -25,
      right: 25,
      top: 23,
      bottom: -23,
      near: 2,
      far: 62,
    });
    this.#fill.position.set(26, 14, 34);
  }

  set({ moon, tilt, fill }: Daylight): void {
    this.#moon.intensity = moon;
    this.#moon.position.set(2, moonHeight * (1 + tilt), -5);
    this.#fill.intensity = fill;
  }

  dispose(): void {
    this.#moon.dispose();
  }
}
