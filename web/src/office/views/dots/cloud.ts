import type { TypedArray } from 'three';
import type { Random } from '../../random';
import type { Packed } from '../../scene/packed';
import { spreadEvenly } from './even';

// what a still point shows
export const kind = { floor: 0, edge: 1, form: 2, name: 3 } as const;

// a point knows from which zoom in pixels per metre it shows, as one byte
export const stepsPerDoubling = 28;
export const shownAt = 0.85; // of that zoom, it fades in up to 1.12

export const zoomOfByte = (byte: number): number =>
  byte ? Math.pow(2, byte / stepsPerDoubling) : 0;

const byteOfZoom = (zoom: number): number =>
  zoom <= 1 ? 0 : Math.min(Math.max(Math.round(Math.log2(zoom) * stepsPerDoubling), 1), 255);

const lineStep = 0.1;
const farthestLine = 420;

export interface Surface {
  position: TypedArray;
  facing: TypedArray; // four signed bytes per corner
  color: TypedArray;
  joint: TypedArray | null; // four per corner, the first one counts
  index: TypedArray;
}

export function surfaceOf({ index, attributes }: Packed): Surface {
  const named = (name: string) => attributes.find((one) => one.name === name)?.array;
  return {
    position: named('position')!,
    facing: named('normal')!,
    color: named('color')!,
    joint: named('skinIndex') ?? null,
    index: index!,
  };
}

export interface Spread {
  finest: number; // metres between points close up
  widest: number; // metres between points from afar
  pixelsApart: number; // screen pixels between points while further ones wait
  size: number;
  brightness: (tone: number) => number;
  lamp: boolean; // points know which way they face
  underside: boolean; // faces turned down get points too
  tag: (joint: number) => number;
  closer?: (joint: number) => number; // where the finest distance is smaller
}

const coarser = 1.35; // from one distance to the next
const candidatesPerPoint = 2.4;

interface Chunk {
  length: number;
  place: Float32Array;
  facing: Int8Array;
  facingWords: Int32Array;
  look: Uint8Array;
  lookWords: Uint32Array;
}

const firstChunk = 1 << 12;
const largestChunk = 1 << 18;

function chunkOf(capacity: number): Chunk {
  const facing = new Int8Array(capacity * 4);
  const look = new Uint8Array(capacity * 4);
  return {
    length: 0,
    place: new Float32Array(capacity * 3),
    facing,
    facingWords: new Int32Array(facing.buffer),
    look,
    lookWords: new Uint32Array(look.buffer),
  };
}

interface Candidates {
  place: Float32Array; // stretched where points come closer
  group: Uint8Array; // the bone, points keep apart only on the same one
  facing: Float32Array;
  bright: Float32Array;
}

// random places all over the triangles, many more than will stay
function candidates(surface: Surface, spread: Spread, random: Random): Candidates {
  const { position, facing, color, joint, index } = surface;
  const { finest, brightness, underside } = spread;
  const places: number[] = [];
  const groups: number[] = [];
  const sides: number[] = [];
  const tones: number[] = [];
  for (let triangle = 0; triangle < index.length; triangle += 3) {
    const a = index[triangle] as number;
    if (!underside && (facing[a * 4 + 1] as number) < -51) continue;
    const b = index[triangle + 1] as number;
    const c = index[triangle + 2] as number;
    const x = position[a * 3] as number;
    const y = position[a * 3 + 1] as number;
    const z = position[a * 3 + 2] as number;
    const ux = (position[b * 3] as number) - x;
    const uy = (position[b * 3 + 1] as number) - y;
    const uz = (position[b * 3 + 2] as number) - z;
    const wx = (position[c * 3] as number) - x;
    const wy = (position[c * 3 + 1] as number) - y;
    const wz = (position[c * 3 + 2] as number) - z;
    const area = Math.hypot(uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx) / 2;
    const bone = joint ? (joint[a * 4] as number) : 0;
    const closer = spread.closer?.(bone) ?? 1;
    const many = (candidatesPerPoint * closer * closer) / (finest * finest);
    const bright = brightness(Math.pow(color[a * 3] as number, 1 / 2.2));
    for (let point = (area * many + random()) | 0; point > 0; point -= 1) {
      let u = random();
      let w = random();
      if (u + w > 1) {
        u = 1 - u;
        w = 1 - w;
      }
      const q = 1 - u - w;
      places.push((x + ux * u + wx * w) * closer, (y + uy * u + wy * w) * closer);
      places.push((z + uz * u + wz * w) * closer);
      for (let axis = 0; axis < 3; axis += 1)
        sides.push(
          (facing[a * 4 + axis] as number) * q +
            (facing[b * 4 + axis] as number) * u +
            (facing[c * 4 + axis] as number) * w,
        );
      groups.push(bone);
      tones.push(bright);
    }
  }
  return {
    place: Float32Array.from(places),
    group: Uint8Array.from(groups),
    facing: Float32Array.from(sides),
    bright: Float32Array.from(tones),
  };
}

// collects points and hands them over sorted by zoom, so a far picture draws only a part
export class Cloud {
  #chunks = [chunkOf(firstChunk)];
  #last = this.#chunks[0]!;
  #counts = new Uint32Array(256);

  // facing in signed bytes, the tag is the kind of a still point and the bone of a body point
  add(
    x: number,
    y: number,
    z: number,
    nx: number,
    ny: number,
    nz: number,
    bright: number,
    size: number,
    from: number,
    tag: number,
  ): void {
    let chunk = this.#last;
    if (chunk.length * 3 === chunk.place.length) chunk = this.#grow();
    const at = chunk.length++;
    const { place, facing, look } = chunk;
    place[at * 3] = x;
    place[at * 3 + 1] = y;
    place[at * 3 + 2] = z;
    facing[at * 4] = nx;
    facing[at * 4 + 1] = ny;
    facing[at * 4 + 2] = nz;
    const byte = byteOfZoom(from);
    look[at * 4] = Math.min(Math.max(bright * 127, 0), 255);
    look[at * 4 + 1] = size * 64;
    look[at * 4 + 2] = byte;
    look[at * 4 + 3] = tag;
    this.#counts[byte]! += 1;
  }

  // six numbers from start on, the closer the zoom the denser the line
  line(ends: ArrayLike<number>, start: number, bright: number, minor: boolean): void {
    const ax = ends[start]!;
    const ay = ends[start + 1]!;
    const az = ends[start + 2]!;
    const dx = ends[start + 3]! - ax;
    const dy = ends[start + 4]! - ay;
    const dz = ends[start + 5]! - az;
    const length = Math.hypot(dx, dy, dz);
    const first = Math.max(minor ? 46 : 0, length < lineStep ? 3.6 / length : 0);
    let parts = Math.max(1, Math.round(length / lineStep));
    for (let level = 0; level < (minor ? 3 : 4); level += 1, parts *= 2) {
      const from = level ? Math.max(first, (3.8 * parts) / length) : first;
      if (from > farthestLine) return;
      // every further level fills the gaps of the ones before
      for (let index = level ? 1 : 0; index <= parts; index += level ? 2 : 1) {
        const at = index / parts;
        this.add(ax + dx * at, ay + dy * at, az + dz * at, 0, 0, 0, bright, 1.3, from, kind.edge);
      }
    }
  }

  // points spread evenly over all triangles
  surface(surface: Surface, spread: Spread, random: Random): void {
    const { size, pixelsApart, lamp, finest, widest } = spread;
    const { place, group, facing, bright } = candidates(surface, spread, random);
    const distances = [finest];
    while (distances[0]! * coarser <= widest) distances.unshift(distances[0]! * coarser);
    const levels = spreadEvenly(place, group, distances);
    for (let one = 0; one < group.length; one += 1) {
      const level = levels[one]!;
      if (!level) continue;
      const bone = group[one]!;
      const closer = spread.closer?.(bone) ?? 1;
      this.add(
        place[one * 3]! / closer,
        place[one * 3 + 1]! / closer,
        place[one * 3 + 2]! / closer,
        lamp ? facing[one * 3]! : 0,
        lamp ? facing[one * 3 + 1]! : 0,
        lamp ? facing[one * 3 + 2]! : 0,
        bright[one]!,
        size,
        level === 1 ? 0 : (pixelsApart * closer) / distances[level - 1]!,
        spread.tag(bone),
      );
    }
  }

  pack(): Packed {
    const next = new Uint32Array(256);
    let total = 0;
    for (let byte = 0; byte < 256; byte += 1) {
      next[byte] = total;
      total += this.#counts[byte]!;
    }
    const position = new Float32Array(total * 3);
    const facing = new Int8Array(total * 4);
    const look = new Uint8Array(total * 4);
    const facingWords = new Int32Array(facing.buffer);
    const lookWords = new Uint32Array(look.buffer);
    for (const chunk of this.#chunks)
      for (let at = 0; at < chunk.length; at += 1) {
        const to = next[chunk.look[at * 4 + 2]!]!++;
        position[to * 3] = chunk.place[at * 3]!;
        position[to * 3 + 1] = chunk.place[at * 3 + 1]!;
        position[to * 3 + 2] = chunk.place[at * 3 + 2]!;
        facingWords[to] = chunk.facingWords[at]!;
        lookWords[to] = chunk.lookWords[at]!;
      }
    return {
      index: null,
      attributes: [
        { name: 'position', array: position, size: 3, normalized: false },
        { name: 'facing', array: facing, size: 4, normalized: true },
        { name: 'look', array: look, size: 4, normalized: false },
      ],
    };
  }

  #grow(): Chunk {
    this.#last = chunkOf(Math.min((this.#last.place.length / 3) * 2, largestChunk));
    this.#chunks.push(this.#last);
    return this.#last;
  }
}

// how many of the sorted points lie below each byte
export function drawSteps(look: Uint8Array): Uint32Array {
  const steps = new Uint32Array(257);
  const total = look.length / 4;
  for (let byte = 1; byte <= 256; byte += 1) {
    let low = steps[byte - 1]!;
    let high = total;
    while (low < high) {
      const middle = (low + high) >> 1;
      if (look[middle * 4 + 2]! < byte) low = middle + 1;
      else high = middle;
    }
    steps[byte] = low;
  }
  return steps;
}

export function drawCount(steps: Uint32Array, zoom: number): number {
  let byte = 0;
  while (byte < 256 && zoomOfByte(byte) * shownAt < zoom) byte += 1;
  return steps[byte]!;
}
