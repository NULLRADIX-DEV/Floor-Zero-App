import { floorSize } from '../src/office/floor/rooms';
import { randomOf } from '../src/office/random';
import type { Brush } from '../src/office/scene/surfaces/brush';
import { drawFloor, pixelsPerMetre } from '../src/office/scene/surfaces/floor';
import { drawNumberBoard } from '../src/office/scene/surfaces/numberBoard';
import { drawPlanBoard } from '../src/office/scene/surfaces/planBoard';
import { drawScreens } from '../src/office/scene/surfaces/screens';
import { boardNumbers, crowd } from './crowd';

interface Surface {
  width: number;
  height: number;
  draw(brush: Brush, width: number, height: number): void;
}

const surfaces: Readonly<Record<string, Surface>> = {
  floor: {
    width: floorSize.width * pixelsPerMetre,
    height: floorSize.depth * pixelsPerMetre,
    draw: (brush, width, height) => drawFloor(brush, width, height, randomOf('floor')),
  },
  screens: {
    width: 1536,
    height: 1152,
    draw: (brush, width, height) => drawScreens(brush, width, height, randomOf('screens')),
  },
  planBoard: {
    width: 1440,
    height: 620,
    draw: (brush, width, height) =>
      drawPlanBoard(brush, width, height, crowd.plan, randomOf('planBoard')),
  },
  numberBoard: {
    width: 1024,
    height: 300,
    draw: (brush, width, height) => drawNumberBoard(brush, width, height, boardNumbers),
  },
};

// one drawing flat, one of its pixels on one pixel of the page
export function flat(name: string): HTMLCanvasElement {
  const surface = surfaces[name];
  if (!surface) throw new Error(`there is no surface ${name}`);
  const canvas = document.createElement('canvas');
  canvas.className = 'surface';
  canvas.width = surface.width;
  canvas.height = surface.height;
  Object.assign(canvas.style, { width: `${surface.width}px`, height: `${surface.height}px` });
  surface.draw(canvas.getContext('2d')!, surface.width, surface.height);
  return canvas;
}
