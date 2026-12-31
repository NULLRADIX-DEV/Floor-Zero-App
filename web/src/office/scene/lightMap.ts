import { tone } from '../tone';
import type { Light } from './kit';
import { sheet } from './shared';
import type { Brush } from './surfaces/brush';

const channels = { ceiling: 0, lamp: 1, screen: 2 } as const;
const falloff = [
  [0, 1],
  [0.18, 0.86],
  [0.4, 0.5],
  [0.7, 0.15],
  [1, 0],
] as const;

interface Box {
  left: number;
  top: number;
  right: number;
  bottom: number;
}

const byte = (value: number) =>
  Math.round(value * 255)
    .toString(16)
    .padStart(2, '0');

// canvas ink from parts 0 to 1
export const ink = (parts: readonly number[], alpha: number): string =>
  `#${parts.map(byte).join('')}${byte(alpha)}`;

const pixelX = (x: number) => (x - sheet.left) * sheet.perMetre;
const pixelZ = (z: number) => (z - sheet.back) * sheet.perMetre;

function boxOf({ x, z, radius, stretch = 1 }: Light): Box {
  const reach = radius * Math.max(1, stretch);
  return {
    left: Math.floor(pixelX(x - reach)),
    top: Math.floor(pixelZ(z - reach)),
    right: Math.ceil(pixelX(x + reach)),
    bottom: Math.ceil(pixelZ(z + reach)),
  };
}

const overlap = (a: Box, b: Box) =>
  a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;

// one channel per kind of light, lights of a desk follow its level
export class LightMap {
  #brush: Brush;
  #lights: readonly Light[];
  #levels = new Map<string, number>();
  #stale: Box[];

  constructor(canvas: HTMLCanvasElement | OffscreenCanvas, lights: readonly Light[]) {
    canvas.width = sheet.width;
    canvas.height = sheet.height;
    this.#brush = canvas.getContext('2d') as Brush;
    this.#lights = lights;
    this.#stale = [{ left: 0, top: 0, right: sheet.width, bottom: sheet.height }];
  }

  set(owner: string, level: number): void {
    if (this.#levelOf(owner) === level) return;
    this.#levels.set(owner, level);
    this.#stale.push(...this.#lights.filter((light) => light.owner === owner).map(boxOf));
  }

  // true when the picture changed
  paint(): boolean {
    if (this.#stale.length === 0) return false;
    for (const box of this.#stale) this.#repaint(box);
    this.#stale = [];
    return true;
  }

  #levelOf(owner: string | undefined): number {
    return (owner === undefined ? undefined : this.#levels.get(owner)) ?? 1;
  }

  #repaint(box: Box): void {
    const brush = this.#brush;
    const [width, height] = [box.right - box.left, box.bottom - box.top];
    brush.save();
    brush.beginPath();
    brush.rect(box.left, box.top, width, height);
    brush.clip();
    brush.fillStyle = tone(0, 0);
    brush.fillRect(box.left, box.top, width, height);
    brush.globalCompositeOperation = 'lighter';
    for (const light of this.#lights) if (overlap(box, boxOf(light))) this.#add(light);
    brush.restore();
  }

  #add(light: Light): void {
    const level = light.strength * this.#levelOf(light.owner);
    if (level <= 0.01) return;
    const brush = this.#brush;
    const radius = light.radius * sheet.perMetre;
    brush.save();
    if (light.clip) {
      const { left, back, right, front } = light.clip;
      brush.beginPath();
      brush.rect(
        pixelX(left),
        pixelZ(back),
        pixelX(right) - pixelX(left),
        pixelZ(front) - pixelZ(back),
      );
      brush.clip();
    }
    brush.translate(pixelX(light.x), pixelZ(light.z));
    brush.rotate(-(light.yaw ?? 0));
    brush.scale(light.stretch ?? 1, 1);
    const glow = brush.createRadialGradient(0, 0, 0, 0, 0, radius);
    const parts = [0, 0, 0];
    parts[channels[light.channel]] = Math.floor(level * 255) / 255;
    for (const [stop, alpha] of falloff) glow.addColorStop(stop, ink(parts, alpha));
    brush.fillStyle = glow;
    brush.fillRect(-radius, -radius, radius * 2, radius * 2);
    brush.restore();
  }
}
