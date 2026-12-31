import type { Kit } from '../../kit';
import { glassTop, wallHeight } from './heights';

const paneWidth = 1.35;

function plinth(kit: Kit, middle: number, width: number): void {
  kit.box(middle, 0, 0, width, wallHeight, 0.1, 0.25, { edge: 0.7 });
  for (const side of [-1, 1])
    kit.small(middle, 0, side * 0.056, width, 0.07, 0.012, 0.3, { edge: 0 });
  kit.box(middle, wallHeight, 0, width, 0.035, 0.14, 0.42, { edge: 0.8 });
}

function glazing(kit: Kit, from: number, to: number): void {
  const width = to - from;
  const middle = (from + to) / 2;
  const height = glassTop - wallHeight;
  const panes = Math.max(1, Math.round(width / paneWidth));
  for (let index = 0; index <= panes; index += 1) {
    const x = from + 0.02 + ((width - 0.04) * index) / panes;
    kit.small(x, wallHeight, 0, 0.035, height, 0.05, 0.3, {
      finish: 'metal',
      minor: false,
      edge: 0.32,
    });
  }
  kit.box(middle, glassTop, 0, width, 0.05, 0.07, 0.3, { edge: 0.75 });
  kit.plane(middle, wallHeight + height / 2, 0, width, height, 1, { finish: 'glass' });
}

export function segment(kit: Kit, from: number, to: number, low: boolean): void {
  plinth(kit, (from + to) / 2, to - from);
  if (!low) glazing(kit, from, to);
}
