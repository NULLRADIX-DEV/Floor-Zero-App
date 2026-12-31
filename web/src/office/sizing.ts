import type { OfficeCamera } from './camera/camera';
import { Quality } from './quality';
import type { OfficeScene } from './scene/scene';
import type { Surface } from './surface';

// gives the size of the host and the quality of the device to renderer and camera
export class Sizing {
  private quality = new Quality(devicePixelRatio);
  private device = devicePixelRatio;
  private given = '';
  private area = '';

  constructor(
    private readonly surface: Surface,
    private readonly scene: OfficeScene,
    private readonly camera: OfficeCamera,
  ) {}

  get ratio(): number {
    return this.quality.step.ratio;
  }

  // true when the picture has to be drawn anew
  fit(): boolean {
    if (devicePixelRatio !== this.device) {
      this.device = devicePixelRatio;
      this.quality = new Quality(devicePixelRatio);
    }
    const { width, height } = this.surface.size;
    if (`${width} ${height}` !== this.area) {
      if (this.area) this.quality.resized();
      this.area = `${width} ${height}`;
    }
    const { ratio, halfShadows } = this.quality.step;
    const asked = `${width} ${height} ${ratio} ${halfShadows}`;
    if (!width || !height || asked === this.given) return false;
    this.given = asked;
    this.scene.size(width, height, ratio);
    this.scene.shadows(halfShadows ? 2 : 1);
    this.camera.free({ width, height });
    return true;
  }

  // only noted: a new size empties the picture, so the next fit applies it before a draw
  take(script: number, interval: number, now: number): void {
    this.quality.take(script, interval, now);
  }
}
