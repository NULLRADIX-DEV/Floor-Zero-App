import {
  BoxGeometry,
  BufferAttribute,
  BufferGeometry,
  CatmullRomCurve3,
  CylinderGeometry,
  EdgesGeometry,
  Euler,
  Float32BufferAttribute,
  LatheGeometry,
  Matrix4,
  PlaneGeometry,
  Quaternion,
  SphereGeometry,
  TorusGeometry,
  TubeGeometry,
  Vector2,
  Vector3,
} from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import type { Area, Piece, PieceKind } from '../floor/pieces';
import type { ScreenKind } from '../floor/shapes';
import type { Random } from '../random';
import { linear } from '../tone';
import { pack, type Packed } from './packed';

export type Finish = 'matte' | 'gloss' | 'metal' | 'cloth' | 'leaf' | 'glow' | 'glass';
export type Vec3 = readonly [number, number, number];

export interface Style {
  finish?: Finish;
  edge?: number; // brightness of the drawn edges, 0 draws none
  minor?: boolean;
  crease?: number; // degrees
  turn?: Vec3; // pitch, yaw, roll around the middle of the shape
  stretch?: Vec3;
  sides?: number; // corners around the axis
  steps?: number; // the second segment count of balls, rings and tubes
  open?: boolean; // cylinder without lids
}

export interface Place {
  x?: number;
  y?: number;
  z?: number;
  yaw?: number;
  pitch?: number;
  roll?: number;
  size?: number;
}

export interface Light {
  x: number;
  z: number;
  radius: number;
  strength: number;
  channel: 'ceiling' | 'lamp' | 'screen';
  owner?: string;
  stretch?: number; // along the own x axis
  yaw?: number;
  clip?: Area; // the light ends at these walls, in floor coordinates
}

export interface ScreenPlace {
  kind: ScreenKind;
  x: number;
  y: number;
  z: number;
  yaw: number; // 0 faces +z
  pitch: number;
  width: number;
  height: number;
  owner: string | null;
}

export interface PartMesh {
  finish: Finish;
  small: boolean; // casts no shadow
  geometry: Packed;
}

export interface Cones {
  geometry: Packed;
  spans: readonly { owner: string; start: number; count: number }[]; // vertices that follow a desk
}

export interface Part {
  meshes: PartMesh[];
  lines: Packed | null; // attribute e: brightness, minor
  cones: Cones | null; // attributes t: 0 at the lamp, on
  lights: Light[];
  screens: ScreenPlace[];
  leds: Float32Array; // x, y, z each
  tips: Float32Array; // x, y, z each
  branches: Float32Array; // from and to each
}

export type PieceBuilder<K extends PieceKind> = (
  kit: Kit,
  piece: Extract<Piece, { kind: K }>,
  random: Random,
) => void;

const shadowRadius = 0.13;
const coneSides = 28;

interface Cone {
  geometry: BufferGeometry;
  owner: string | null;
}

export class Kit {
  #matrix = new Matrix4();
  #meshes = new Map<string, { finish: Finish; small: boolean; shapes: BufferGeometry[] }>();
  #linePositions: number[] = [];
  #lineLooks: number[] = [];
  #cones: Cone[] = [];
  #unlit: Cone[] = [];
  #lights: Light[] = [];
  #screens: ScreenPlace[] = [];
  #leds: number[] = [];
  #tips: number[] = [];
  #branches: number[] = [];

  at(place: Place, draw: () => void): void {
    const { x = 0, y = 0, z = 0, yaw = 0, pitch = 0, roll = 0, size = 1 } = place;
    const outer = this.#matrix;
    const local = new Matrix4().compose(
      new Vector3(x, y, z),
      new Quaternion().setFromEuler(new Euler(pitch, yaw, roll, 'YXZ')),
      new Vector3(size, size, size),
    );
    this.#matrix = outer.clone().multiply(local);
    draw();
    this.#matrix = outer;
  }

  // x, z is the middle, y the bottom
  box(
    x: number,
    y: number,
    z: number,
    width: number,
    height: number,
    depth: number,
    tone: number,
    style: Style = {},
  ): this {
    const geometry = new BoxGeometry(width, height, depth);
    return this.#put(geometry, x, y + height / 2, z, tone, { edge: 0.5, ...style });
  }

  small(
    x: number,
    y: number,
    z: number,
    width: number,
    height: number,
    depth: number,
    tone: number,
    style: Style = {},
  ): this {
    return this.box(x, y, z, width, height, depth, tone, { edge: 0.34, minor: true, ...style });
  }

  soft(
    x: number,
    y: number,
    z: number,
    width: number,
    height: number,
    depth: number,
    tone: number,
    radius = 0.05,
    style: Style = {},
  ): this {
    const round = Math.min(radius, width / 2.01, height / 2.01, depth / 2.01);
    const geometry = new RoundedBoxGeometry(width, height, depth, 3, round);
    return this.#put(geometry, x, y + height / 2, z, tone, { finish: 'cloth', ...style });
  }

  cylinder(
    x: number,
    y: number,
    z: number,
    bottom: number,
    top: number,
    height: number,
    tone: number,
    style: Style = {},
  ): this {
    const geometry = new CylinderGeometry(top, bottom, height, style.sides ?? 20, 1, style.open);
    return this.#put(geometry, x, y + height / 2, z, tone, { edge: 0.4, minor: true, ...style });
  }

  ball(x: number, y: number, z: number, radius: number, tone: number, style: Style = {}): this {
    const geometry = new SphereGeometry(radius, style.sides ?? 14, style.steps ?? 10);
    return this.#put(geometry, x, y, z, tone, style);
  }

  // lies in the x y plane until turned
  ring(
    x: number,
    y: number,
    z: number,
    radius: number,
    thickness: number,
    tone: number,
    style: Style = {},
  ): this {
    const geometry = new TorusGeometry(radius, thickness, style.steps ?? 8, style.sides ?? 28);
    return this.#put(geometry, x, y, z, tone, style);
  }

  // profile: radius, height pairs from the bottom up
  turned(
    profile: readonly (readonly [number, number])[],
    x: number,
    y: number,
    z: number,
    tone: number,
    style: Style = {},
  ): this {
    const points = profile.map(([radius, height]) => new Vector2(radius, height));
    return this.#put(new LatheGeometry(points, style.sides ?? 22), x, y, z, tone, style);
  }

  tube(points: readonly Vec3[], radius: number, tone: number, style: Style = {}): this {
    const curve = new CatmullRomCurve3(points.map((point) => new Vector3(...point)));
    const geometry = new TubeGeometry(
      curve,
      style.steps ?? points.length * 5,
      radius,
      style.sides ?? 6,
    );
    return this.add(geometry, tone, style);
  }

  // x, y, z is the middle, it faces +z until turned
  plane(
    x: number,
    y: number,
    z: number,
    width: number,
    height: number,
    tone: number,
    style: Style = {},
  ): this {
    return this.#put(new PlaneGeometry(width, height), x, y, z, tone, style);
  }

  // the kit takes the geometry over and changes it
  add(geometry: BufferGeometry, tone: number, style: Style = {}): this {
    return this.#put(geometry, 0, 0, 0, tone, style);
  }

  line(from: Vec3, to: Vec3, light = 0.6, minor = false): this {
    for (const end of [from, to]) this.#lineEnd(this.#point(...end), light, minor);
    return this;
  }

  // light cone, belongs to the lamp below: the next painted light gives it its owner
  cone(x: number, y: number, z: number, top: number, bottom: number, height: number): void {
    const geometry = new CylinderGeometry(top, bottom, height, coneSides, 1, true);
    geometry.translate(x, y - height / 2, z).applyMatrix4(this.#matrix);
    const uv = geometry.getAttribute('uv');
    const along = Float32Array.from({ length: uv.count }, (_, index) => 1 - uv.getY(index));
    geometry.setAttribute('t', new BufferAttribute(along, 1));
    geometry.setAttribute('on', new BufferAttribute(new Float32Array(uv.count).fill(1), 1));
    geometry.deleteAttribute('uv');
    this.#unlit.push({ geometry, owner: null });
  }

  // a cone no light has claimed belongs to nobody
  closeCones(): void {
    this.#cones.push(...this.#unlit);
    this.#unlit = [];
  }

  // painted light on the floor
  light(light: Light): void {
    const at = this.#point(light.x, 0, light.z);
    this.#lights.push({ ...light, x: at.x, z: at.z, yaw: this.#yaw() + (light.yaw ?? 0) });
    for (const cone of this.#unlit) this.#cones.push({ ...cone, owner: light.owner ?? null });
    this.#unlit = [];
  }

  // turns with the yaw of the kit, pitch only from the options
  screen(
    kind: ScreenKind,
    x: number,
    y: number,
    z: number,
    width: number,
    height: number,
    options: { pitch?: number; yaw?: number; owner?: string } = {},
  ): void {
    const at = this.#point(x, y, z);
    this.#screens.push({
      kind,
      x: at.x,
      y: at.y,
      z: at.z,
      yaw: this.#yaw() + (options.yaw ?? 0),
      pitch: options.pitch ?? 0,
      width,
      height,
      owner: options.owner ?? null,
    });
  }

  led(x: number, y: number, z: number): void {
    this.#leds.push(...this.#point(x, y, z));
  }

  // memory tree
  branch(from: Vec3, to: Vec3): void {
    this.#branches.push(...this.#point(...from), ...this.#point(...to));
  }

  tip(x: number, y: number, z: number): void {
    this.#tips.push(...this.#point(x, y, z));
  }

  finish(): Part {
    return {
      meshes: [...this.#meshes.values()].map(({ finish, small, shapes }) => ({
        finish,
        small,
        geometry: pack(mergeGeometries(shapes)),
      })),
      lines: this.#packLines(),
      cones: this.#packCones(),
      lights: this.#lights,
      screens: this.#screens,
      leds: new Float32Array(this.#leds),
      tips: new Float32Array(this.#tips),
      branches: new Float32Array(this.#branches),
    };
  }

  #put(
    geometry: BufferGeometry,
    x: number,
    y: number,
    z: number,
    tone: number,
    style: Style,
  ): this {
    const { finish = 'matte', edge = 0, minor = false, crease = 28, turn, stretch } = style;
    if (stretch) geometry.scale(...stretch);
    if (turn) geometry.applyMatrix4(new Matrix4().makeRotationFromEuler(new Euler(...turn, 'YXZ')));
    geometry.translate(x, y, z);
    if (edge > 0) this.#edges(geometry, edge, minor, crease);
    const count = geometry.getAttribute('position').count;
    if (!geometry.index) geometry.setIndex([...Array(count).keys()]);
    if (!geometry.hasAttribute('normal')) geometry.computeVertexNormals();
    for (const name of Object.keys(geometry.attributes))
      if (name !== 'position' && name !== 'normal') geometry.deleteAttribute(name);
    geometry.applyMatrix4(this.#matrix);
    const color = new Float32Array(count * 3).fill(finish === 'glow' ? tone : linear(tone));
    geometry.setAttribute('color', new Float32BufferAttribute(color, 3));
    geometry.computeBoundingSphere();
    this.#keep(finish, minor || geometry.boundingSphere!.radius <= shadowRadius, geometry);
    return this;
  }

  #keep(finish: Finish, small: boolean, shape: BufferGeometry): void {
    const key = `${finish}:${small}`;
    const mesh = this.#meshes.get(key);
    if (mesh) mesh.shapes.push(shape);
    else this.#meshes.set(key, { finish, small, shapes: [shape] });
  }

  #edges(geometry: BufferGeometry, light: number, minor: boolean, crease: number): void {
    const ends = new EdgesGeometry(geometry, crease).getAttribute('position');
    for (let index = 0; index < ends.count; index += 1) {
      const end = new Vector3().fromBufferAttribute(ends, index).applyMatrix4(this.#matrix);
      this.#lineEnd(end, light, minor);
    }
  }

  #lineEnd(end: Vector3, light: number, minor: boolean): void {
    this.#linePositions.push(...end);
    this.#lineLooks.push(light, minor ? 1 : 0);
  }

  #point(x: number, y: number, z: number): Vector3 {
    return new Vector3(x, y, z).applyMatrix4(this.#matrix);
  }

  #yaw(): number {
    return Math.atan2(this.#matrix.elements[8]!, this.#matrix.elements[10]!);
  }

  #packLines(): Packed | null {
    if (this.#linePositions.length === 0) return null;
    const lines = new BufferGeometry();
    lines.setAttribute('position', new Float32BufferAttribute(this.#linePositions, 3));
    lines.setAttribute('e', new Float32BufferAttribute(this.#lineLooks, 2));
    return pack(lines);
  }

  #packCones(): Cones | null {
    this.closeCones();
    const cones = this.#cones;
    if (cones.length === 0) return null;
    const spans: { owner: string; start: number; count: number }[] = [];
    let start = 0;
    for (const { geometry, owner } of cones) {
      const count = geometry.getAttribute('position').count;
      if (owner !== null) spans.push({ owner, start, count });
      start += count;
    }
    return { geometry: pack(mergeGeometries(cones.map((cone) => cone.geometry))), spans };
  }
}
