import {
  BufferGeometry,
  Euler,
  Float32BufferAttribute,
  Matrix4,
  Mesh,
  PlaneGeometry,
  Quaternion,
  Vector3,
  type Material,
} from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { pace } from '../../../motion/pace';
import { pull, settle, type Spring } from '../../../motion/spring';
import { pieces } from '../../floor/pieces';
import { between, pieceKey, randomOf } from '../../random';
import { ceoId } from '../../state';
import type { ScreenPlace } from '../kit';
import { screenKinds } from './screens';

interface Lamp {
  spring: Spring;
  goal: number;
}

const corners = 4;
const backGap = 0.05;
const freeDesks = new Set(
  pieces.flatMap((piece) => (piece.kind === 'desk' && !piece.used ? [piece.id] : [])),
);

const manned = ({ owner }: ScreenPlace) =>
  owner !== null && owner !== ceoId && !freeDesks.has(owner);

function quad(place: ScreenPlace, behind: number): BufferGeometry {
  const geometry = new PlaneGeometry(1, 1).translate(0, 0, -behind);
  geometry.applyMatrix4(
    new Matrix4().compose(
      new Vector3(place.x, place.y, place.z),
      new Quaternion().setFromEuler(new Euler(place.pitch, place.yaw, 0, 'YXZ')),
      new Vector3(place.width, place.height, 1),
    ),
  );
  const every = (...values: number[]) =>
    new Float32BufferAttribute(Array(corners).fill(values).flat(), values.length);
  const random = randomOf(pieceKey('screen', place.x, place.z));
  geometry.setAttribute('size', every(place.width, place.height));
  geometry.setAttribute('kind', every(screenKinds.indexOf(place.kind)));
  geometry.setAttribute('seed', every(between(random, 0, 100)));
  geometry.setAttribute('power', every(place.owner === null ? 1 : 0));
  return geometry;
}

// the back is read from behind, so its picture is mirrored
function mirrored(geometry: BufferGeometry): BufferGeometry {
  const uv = geometry.getAttribute('uv');
  for (let index = 0; index < uv.count; index += 1) uv.setX(index, 1 - uv.getX(index));
  return geometry;
}

const joined = (quads: BufferGeometry[]) =>
  quads.length ? mergeGeometries(quads) : new BufferGeometry();

export class ScreenMesh {
  readonly front: Mesh;
  readonly back: Mesh; // only the dotted view shows it
  readonly #lamps = new Map<string, Lamp>();
  readonly #sides: readonly (readonly [Mesh, readonly ScreenPlace[]])[];

  constructor(places: readonly ScreenPlace[], material: Material) {
    const people = places.filter(manned);
    this.front = new Mesh(joined(places.map((place) => quad(place, 0))), material);
    this.back = new Mesh(joined(people.map((place) => mirrored(quad(place, backGap)))), material);
    this.back.visible = false;
    this.#sides = [
      [this.front, places],
      [this.back, people],
    ];
    for (const { owner } of places)
      if (owner !== null) this.#lamps.set(owner, { spring: { value: 0, speed: 0 }, goal: 0 });
  }

  set(owner: string, on: boolean): void {
    const lamp = this.#lamps.get(owner);
    if (lamp) lamp.goal = on ? 1 : 0;
  }

  step(seconds: number): void {
    const moved = new Set<string>();
    for (const [owner, { spring, goal }] of this.#lamps) {
      if (spring.value === goal && spring.speed === 0) continue;
      pull(spring, goal, pace.lightRate, seconds);
      if (Math.abs(spring.value - goal) < 0.001) settle(spring, goal);
      moved.add(owner);
    }
    if (moved.size) this.#write(moved);
  }

  dispose(): void {
    this.front.geometry.dispose();
    this.back.geometry.dispose();
  }

  #write(moved: ReadonlySet<string>): void {
    for (const [mesh, places] of this.#sides) {
      const power = mesh.geometry.getAttribute('power');
      for (let index = 0; index < places.length; index += 1) {
        const { owner } = places[index]!;
        if (owner === null || !moved.has(owner)) continue;
        const { value } = this.#lamps.get(owner)!.spring;
        for (let corner = 0; corner < corners; corner += 1)
          power.setX(index * corners + corner, value);
      }
      if (power) power.needsUpdate = true;
    }
  }
}
