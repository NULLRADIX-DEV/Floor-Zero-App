import {
  BufferAttribute,
  BufferGeometry,
  CatmullRomCurve3,
  Float32BufferAttribute,
  SphereGeometry,
  TubeGeometry,
  Vector3,
} from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { linear } from '../../tone';
import { bones } from '../skeleton';

export type Vec3 = readonly [number, number, number];

// y, half width, half depth, x, z, squareness below 1
export type Ring = readonly [number, number, number, number?, number?, number?];

export interface Tones {
  skin: number;
  hair: number;
  cloth: number;
  trim: number;
  pants: number;
}

export interface Placing {
  at?: Vec3;
  turn?: Vec3; // about x, then y, then z
}

// an end buried in something else needs no lid
export type Bare = 'first' | 'last' | 'both';

export function loft(rings: readonly Ring[], corners = 14, bare?: Bare): BufferGeometry {
  const positions: number[] = [];
  const index: number[] = [];
  for (const [y, width, depth, x = 0, z = 0, square = 1] of rings)
    for (let corner = 0; corner < corners; corner += 1) {
      const angle = (corner / corners) * Math.PI * 2;
      const cos = Math.cos(angle);
      const sin = Math.sin(angle);
      positions.push(
        x + Math.sign(cos) * Math.pow(Math.abs(cos), square) * width,
        y,
        z + Math.sign(sin) * Math.pow(Math.abs(sin), square) * depth,
      );
    }
  const upwards = rings.at(-1)![0] > rings[0]![0];
  const next = (ring: number, corner: number) => ring * corners + ((corner + 1) % corners);
  for (let ring = 0; ring < rings.length - 1; ring += 1)
    for (let corner = 0; corner < corners; corner += 1) {
      const a = ring * corners + corner;
      const b = next(ring, corner);
      const c = a + corners;
      const d = b + corners;
      if (upwards) index.push(a, c, b, b, c, d);
      else index.push(a, b, c, b, d, c);
    }
  const walls = index.length;
  for (const ring of [0, rings.length - 1]) {
    const middle = positions.length / 3;
    const [y, , , x = 0, z = 0] = rings[ring]!;
    positions.push(x, y, z);
    for (let corner = 0; corner < corners; corner += 1) {
      const a = ring * corners + corner;
      const b = next(ring, corner);
      if ((ring === 0) === upwards) index.push(middle, a, b);
      else index.push(middle, b, a);
    }
  }
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new Float32BufferAttribute(positions, 3));
  geometry.setIndex(index);
  geometry.computeVertexNormals();
  // lids go after the normals, so the walls are shaded as if closed
  const lid = corners * 3;
  const skipped = {
    first: bare === 'first' || bare === 'both',
    last: bare === 'last' || bare === 'both',
  };
  geometry.setIndex([
    ...index.slice(0, walls),
    ...(skipped.first ? [] : index.slice(walls, walls + lid)),
    ...(skipped.last ? [] : index.slice(walls + lid)),
  ]);
  return geometry;
}

export interface Round {
  stretch?: Vec3;
  around?: number;
  down?: number;
  // only this part of the way around, for balls half sunk into something
  from?: number;
  sweep?: number;
}

export const frontHalf = { from: 0, sweep: Math.PI } as const;

export function ball(radius: number, round: Round = {}) {
  const { stretch = [1, 1, 1], around = 12, down = 9, from = 0, sweep = Math.PI * 2 } = round;
  const segments = Math.round((around * sweep) / (Math.PI * 2));
  return new SphereGeometry(radius, segments, down, from, sweep).scale(...stretch);
}

// drops the triangles nobody can see
export function cull<G extends BufferGeometry>(
  geometry: G,
  hidden: (x: number, y: number, z: number) => boolean,
): G {
  const position = geometry.getAttribute('position');
  const index = geometry.getIndex()!;
  const unseen = (corner: number) => {
    const vertex = index.getX(corner);
    return hidden(position.getX(vertex), position.getY(vertex), position.getZ(vertex));
  };
  const kept: number[] = [];
  for (let start = 0; start < index.count; start += 3)
    if (![start, start + 1, start + 2].every(unseen))
      kept.push(index.getX(start), index.getX(start + 1), index.getX(start + 2));
  geometry.setIndex(kept);
  return geometry;
}

export function tube(points: readonly Vec3[], radius: number, segments = 10, sides = 6) {
  const curve = new CatmullRomCurve3(points.map((point) => new Vector3(...point)));
  return new TubeGeometry(curve, segments, radius, sides);
}

// a fan over the far end, so that nobody looks into the pipe
export function tip(pipe: TubeGeometry): BufferGeometry {
  const { path, tubularSegments, radialSegments } = pipe.parameters;
  const ring = tubularSegments * (radialSegments + 1);
  const position = pipe.getAttribute('position');
  const positions = [...path.getPointAt(1).toArray()];
  for (let corner = 0; corner <= radialSegments; corner += 1)
    positions.push(
      position.getX(ring + corner),
      position.getY(ring + corner),
      position.getZ(ring + corner),
    );
  const index: number[] = [];
  for (let corner = 1; corner <= radialSegments; corner += 1) index.push(0, corner + 1, corner);
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new Float32BufferAttribute(positions, 3));
  geometry.setIndex(index);
  geometry.computeVertexNormals();
  return geometry;
}

export const lying: Vec3 = [Math.PI / 2, 0, 0];

// darker lines between the hair
export function strands(geometry: BufferGeometry): void {
  const position = geometry.getAttribute('position');
  const color = geometry.getAttribute('color');
  for (let vertex = 0; vertex < position.count; vertex += 1) {
    const angle = Math.atan2(position.getZ(vertex), position.getX(vertex));
    const height = position.getY(vertex);
    const shade =
      color.getX(vertex) *
      (0.72 + 0.3 * Math.sin(angle * 17 + height * 30) + 0.22 * Math.sin(angle * 31 - height * 50));
    color.setXYZ(vertex, shade, shade, shade);
  }
}

const boneNames = bones.map((bone) => bone.name);

// every vertex follows exactly one bone, its place is counted from that bone
export class Body {
  #shapes: BufferGeometry[] = [];

  add(bone: string, geometry: BufferGeometry, tone: number, placing: Placing = {}): BufferGeometry {
    const { at = [0, 0, 0], turn = [0, 0, 0] } = placing;
    const joint = boneNames.indexOf(bone);
    if (joint < 0) throw new Error(`there is no bone ${bone}`);
    geometry
      .rotateX(turn[0])
      .rotateY(turn[1])
      .rotateZ(turn[2])
      .translate(...at);
    const count = geometry.getAttribute('position').count;
    if (!geometry.index) geometry.setIndex([...Array(count).keys()]);
    geometry.deleteAttribute('uv');
    const skinIndex = new Uint16Array(count * 4);
    const skinWeight = new Float32Array(count * 4);
    for (let vertex = 0; vertex < count; vertex += 1) {
      skinIndex[vertex * 4] = joint;
      skinWeight[vertex * 4] = 1;
    }
    const color = new Float32Array(count * 3).fill(linear(tone));
    geometry.setAttribute('color', new BufferAttribute(color, 3));
    geometry.setAttribute('skinIndex', new BufferAttribute(skinIndex, 4));
    geometry.setAttribute('skinWeight', new BufferAttribute(skinWeight, 4));
    this.#shapes.push(geometry);
    return geometry;
  }

  finish(): BufferGeometry {
    return mergeGeometries(this.#shapes);
  }
}
