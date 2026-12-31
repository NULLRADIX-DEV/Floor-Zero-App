import { floorSize } from '../../floor/rooms';
import { randomOf } from '../../random';
import type { Finish, Part } from '../../scene/kit';
import type { Packed } from '../../scene/packed';
import type { OfficeDots, OfficeParts } from '../../scene/workshop';
import { tone } from '../../tone';
import { Cloud, kind, surfaceOf } from './cloud';

interface Dotting {
  finest: number; // metres between points close up
  widest: number;
  pixelsApart: number;
  brightness: (tone: number) => number;
}

const dotting = (
  finest: number,
  widest: number,
  pixelsApart: number,
  dim: number,
  gain: number,
): Dotting => ({
  finest,
  widest,
  pixelsApart,
  brightness: (value) => dim + gain * value,
});

// flat things are drawn by their edges and their dark body alone
const finishes: Partial<Record<Finish, Dotting>> = {
  cloth: dotting(0.028, 0.1, 4.5, 0.22, 0.5),
  leaf: dotting(0.016, 0.05, 3.5, 0.3, 0.6),
  glow: dotting(0.03, 0.06, 4, 0.9, 0),
};

const arrayOf = (lines: Packed, name: string) =>
  lines.attributes.find((one) => one.name === name)!.array;

function addSurfaces(cloud: Cloud, part: Part, name: string): void {
  for (const { finish, small, geometry } of part.meshes) {
    const look = finishes[finish];
    if (!look) continue;
    const leaf = finish === 'leaf';
    cloud.surface(
      surfaceOf(geometry),
      {
        ...look,
        size: 1.3,
        lamp: !leaf,
        underside: leaf,
        tag: () => kind.form,
      },
      randomOf(`dots:${name}:${finish}:${small}`),
    );
  }
}

function addEdges(cloud: Cloud, part: Part): void {
  if (!part.lines) return;
  const ends = arrayOf(part.lines, 'position');
  const looks = arrayOf(part.lines, 'e');
  for (let end = 0; end * 3 < ends.length; end += 2) {
    const bright = Math.min(0.5 + 1.2 * (looks[end * 2] as number), 1);
    cloud.line(ends, end * 3, bright, looks[end * 2 + 1] !== 0);
  }
}

function addPart(cloud: Cloud, part: Part, name: string): Cloud {
  addSurfaces(cloud, part, name);
  addEdges(cloud, part);
  return cloud;
}

// two regular grids, the finer one only close up
const floorGrids = [
  { step: 0.5, from: 0 },
  { step: 0.25, from: 90 },
];
const floorBright = 0.2;
const markBright = 0.5;
const signAt = { x: 3.6, z: 3.7 };
const signRings = [
  { radius: 1.55, points: 160, bright: 0.6 },
  { radius: 1.7, points: 176, bright: 0.35 },
];

function addGrids(cloud: Cloud): void {
  floorGrids.forEach(({ step, from }, level) => {
    for (let row = 0; row < floorSize.depth / step; row += 1)
      for (let column = 0; column < floorSize.width / step; column += 1) {
        // the coarser grid has these already
        if (level && column % 2 && row % 2) continue;
        const x = (column + 0.5) * step - (level ? step / 2 : 0);
        const z = (row + 0.5) * step - (level ? step / 2 : 0);
        cloud.add(x, 0.004, z, 0, 0, 0, floorBright, 1.2, from, kind.floor);
      }
  });
}

// the marks of the two corridors and the ring in the room of the CEO
function addMarks(cloud: Cloud): void {
  const mark = (x: number, z: number, bright: number) =>
    cloud.add(x, 0.006, z, 0, 0, 0, bright, 1.3, 0, kind.edge);
  for (let x = 0.5; x < floorSize.width; x += 1)
    for (const along of [-0.05, 0, 0.05]) mark(x, 8 + along, markBright);
  for (let z = 9.5; z < 22; z += 1)
    for (const along of [-0.05, 0, 0.05]) mark(16 + along, z, markBright);
  for (const { radius, points, bright } of signRings)
    for (let point = 0; point < points; point += 1) {
      const angle = (point / points) * Math.PI * 2;
      mark(signAt.x + Math.cos(angle) * radius, signAt.z + Math.sin(angle) * radius, bright);
    }
}

const branchStep = 0.02;

// the memory tree
function addBranches(cloud: Cloud, branches: Float32Array): void {
  for (let at = 0; at < branches.length; at += 6) {
    const [x, y, z, toX, toY, toZ] = branches.subarray(at, at + 6) as unknown as number[];
    const length = Math.hypot(toX! - x!, toY! - y!, toZ! - z!);
    const points = Math.max(3, Math.round(length / branchStep));
    for (let point = 0; point < points; point += 1) {
      const t = point / points;
      cloud.add(
        x! + (toX! - x!) * t,
        y! + (toY! - y!) * t,
        z! + (toZ! - z!) * t,
        0,
        0,
        0,
        0.7,
        1.4,
        point % 2 ? 55 : 0,
        kind.form,
      );
    }
  }
}

function drawnPixels(
  width: number,
  height: number,
  draw: (brush: OffscreenCanvasRenderingContext2D) => void,
): Uint8ClampedArray {
  const brush = new OffscreenCanvas(width, height).getContext('2d', { willReadFrequently: true })!;
  draw(brush);
  return brush.getImageData(0, 0, width, height).data;
}

const name = 'FLOOR ZERO';
const nameFont = '800 200px "Roboto Flex Variable"';
const nameCanvas = { width: 1400, height: 240 };
const nameWidth = 29; // metres
const nameStep = 7; // canvas pixels between two points

function addName(cloud: Cloud): void {
  const { width, height } = nameCanvas;
  const drawn = drawnPixels(width, height, (brush) => {
    brush.fillStyle = tone(1);
    brush.textBaseline = 'middle';
    brush.font = nameFont;
    const fit = Math.min(1, (width - 40) / brush.measureText(name).width);
    brush.setTransform(fit, 0, 0, 1, 0, 0);
    brush.fillText(name, 10 / fit, 128);
  });
  for (let down = 0; down < height; down += nameStep)
    for (let across = 0; across < width; across += nameStep) {
      if (drawn[(down * width + across) * 4 + 3]! < 128) continue;
      cloud.add(
        floorSize.width / 2 + (across / width - 0.5) * nameWidth,
        -0.3,
        floorSize.depth + 3.1 + ((down / height - 0.5) * nameWidth * height) / width,
        0,
        0,
        0,
        0.9,
        1.6,
        0,
        kind.name,
      );
    }
}

// the dots of some solid parts alone
export const partCloud = (part: Part, name: string): Packed =>
  addPart(new Cloud(), part, name).pack();

const standingCloud = 'standing';

// the standing office as one cloud, every movable piece as one of its own, named like its object
export function officeDots({ standing, movable }: OfficeParts): OfficeDots {
  const office = addPart(new Cloud(), standing, standingCloud);
  addGrids(office);
  addMarks(office);
  addBranches(office, standing.branches);
  addName(office);
  const clouds: Record<string, Packed> = { [standingCloud]: office.pack() };
  for (const { kind: piece, id, part } of movable) {
    const name = `${piece}:${id}`;
    clouds[name] = partCloud(part, name);
  }
  return clouds;
}
