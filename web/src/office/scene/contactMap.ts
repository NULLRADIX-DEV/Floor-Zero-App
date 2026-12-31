import type { Texture } from 'three';
import { footprintsOf, type Footprint } from '../floor/footprints';
import { pieces } from '../floor/pieces';
import { tone } from '../tone';
import { ink } from './lightMap';
import { mapTexture, sheet } from './shared';
import type { Brush } from './surfaces/brush';

// the soft dark under furniture, a canvas without filter leaves the edges hard
export function paintContacts(
  canvas: HTMLCanvasElement | OffscreenCanvas,
  footprints: readonly Footprint[],
): void {
  canvas.width = sheet.width;
  canvas.height = sheet.height;
  const brush = canvas.getContext('2d') as Brush;
  brush.fillStyle = tone(0, 0);
  brush.fillRect(0, 0, sheet.width, sheet.height);
  for (const { x, z, width, depth, yaw, shade, soft } of footprints) {
    brush.save();
    brush.globalCompositeOperation = 'lighten';
    brush.translate((x - sheet.left) * sheet.perMetre, (z - sheet.back) * sheet.perMetre);
    brush.rotate(-yaw);
    brush.filter = `blur(${soft * sheet.perMetre * 0.5}px)`;
    brush.fillStyle = ink([1, 1, 1], shade);
    const across = (width + soft * 0.6) * sheet.perMetre;
    const along = (depth + soft * 0.6) * sheet.perMetre;
    brush.fillRect(-across / 2, -along / 2, across, along);
    brush.restore();
  }
}

// the soft dark under all furniture of the plan
export function contactTexture(): Texture {
  const canvas = document.createElement('canvas');
  paintContacts(canvas, pieces.flatMap(footprintsOf));
  return mapTexture(canvas);
}
