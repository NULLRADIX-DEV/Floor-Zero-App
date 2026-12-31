import { OfficeCamera } from '../../src/office/camera/camera';
import type { Company, Figure } from '../../src/office/sim/shapes';
import type { Lens } from '../../src/office/views/view';

export const frame = 1 / 60;

export const figureAt = (id: string, x: number, z: number, over: Partial<Figure> = {}): Figure =>
  ({ id, x, y: 0, z, yaw: 0, seated: 0, ...over }) as Figure;

export const companyOf = (...figures: Figure[]): Pick<Company, 'figures' | 'figure'> => ({
  figures,
  figure: (id) => figures.find((figure) => figure.id === id) ?? null,
});

export function cameraAt(company = companyOf(), width = 1440, height = 900): OfficeCamera {
  const camera = new OfficeCamera();
  camera.free({ width, height });
  camera.step(frame, company);
  return camera;
}

export function run(camera: OfficeCamera, seconds: number, company = companyOf()): void {
  for (let at = 0; at < seconds - 1e-9; at += frame) camera.step(frame, company);
}

const read = ({ x, y, z, distance, spread, azimuth, polar }: Lens) => [
  x,
  y,
  z,
  Math.log(distance * spread),
  azimuth,
  polar,
];

// the largest step of each value and the largest change of speed between two frames
export class Motion {
  readonly steps = [0, 0, 0, 0, 0, 0];
  readonly kinks = [0, 0, 0, 0, 0, 0];
  private last: number[];
  private speeds: number[] | null = null;

  constructor(private readonly camera: OfficeCamera) {
    this.last = read(camera.lens);
  }

  watch(frames: number, company = companyOf(), each: (index: number) => void = () => {}): void {
    for (let index = 0; index < frames; index += 1) {
      each(index);
      this.camera.step(frame, company);
      const now = read(this.camera.lens);
      const speeds = now.map((value, at) => (value - this.last[at]!) / frame);
      speeds.forEach((speed, at) => {
        this.steps[at] = Math.max(this.steps[at]!, Math.abs(speed * frame));
        if (this.speeds)
          this.kinks[at] = Math.max(this.kinks[at]!, Math.abs(speed - this.speeds[at]!));
      });
      this.speeds = speeds;
      this.last = now;
    }
  }
}
