import {
  Group,
  InstancedMesh,
  Matrix4,
  Vector3,
  type BufferAttribute,
  type BufferGeometry,
  type LineSegments,
  type Material,
  type Mesh,
  type Object3D,
} from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import type { Chair } from '../sim/shapes';
import type { Materials } from './materials';
import { partObjects } from './partObjects';
import type { MovablePart } from './workshop';

// chairs that look alike share one shape, each stands at its own place
interface Likeness {
  look: Mesh;
  seats: Seat[];
}

// the edges of all chairs are one object, a moved chair rewrites its own
interface Edges {
  start: number;
  local: Float32Array;
}

interface Seat {
  anchor: Group; // stands where the chair stands
  places: { mesh: InstancedMesh; index: number }[];
  edges: Edges | null;
}

const sameValues = (one: BufferGeometry, other: BufferGeometry) =>
  ['position', 'color'].every((name) => {
    const [a, b] = [one.getAttribute(name).array, other.getAttribute(name).array];
    return a.length === b.length && a.every((value, index) => value === b[index]);
  });

const alike = (one: Mesh, other: Mesh) =>
  one.material === other.material &&
  one.castShadow === other.castShadow &&
  sameValues(one.geometry, other.geometry);

const matrixOf = (anchor: Group) =>
  new Matrix4()
    .makeRotationY(anchor.rotation.y)
    .setPosition(anchor.position.x, anchor.position.y, anchor.position.z);

export class Chairs {
  readonly object = new Group();
  readonly anchors: readonly Object3D[];
  readonly #seats = new Map<string, Seat>();
  #lines: LineSegments | null = null;

  constructor(pieces: readonly MovablePart[], materials: Materials, depth: Material) {
    this.object.name = 'chairs';
    const likenesses: Likeness[] = [];
    const edged: { seat: Seat; lines: LineSegments }[] = [];
    for (const { id, x, y, z, yaw, part } of pieces) {
      const anchor = new Group();
      anchor.name = `chair:${id}`;
      anchor.position.set(x, y, z);
      anchor.rotation.y = yaw;
      const seat: Seat = { anchor, places: [], edges: null };
      this.#seats.set(id, seat);
      const { solids, lines } = partObjects(part, materials, depth, ['position']);
      for (const solid of solids) {
        const likeness = likenesses.find(({ look }) => alike(look, solid));
        if (likeness) likeness.seats.push(seat);
        else likenesses.push({ look: solid, seats: [seat] });
      }
      if (lines) edged.push({ seat, lines });
    }
    for (const likeness of likenesses) this.#instance(likeness, depth);
    this.#join(edged);
    for (const seat of this.#seats.values()) this.#put(seat);
    this.anchors = [...this.#seats.values()].map(({ anchor }) => anchor);
  }

  follow(chairs: readonly Chair[]): void {
    for (const { id, x, z, yaw } of chairs) {
      const seat = this.#seats.get(id);
      if (!seat) continue;
      const { anchor } = seat;
      if (anchor.position.x === x && anchor.position.z === z && anchor.rotation.y === yaw) continue;
      anchor.position.set(x, anchor.position.y, z);
      anchor.rotation.y = yaw;
      this.#put(seat);
    }
  }

  dispose(): void {
    for (const child of this.object.children) {
      (child as Mesh).geometry.dispose();
      if (child instanceof InstancedMesh) child.dispose();
    }
  }

  #instance({ look, seats }: Likeness, depth: Material): void {
    const mesh = new InstancedMesh(look.geometry, look.material, seats.length);
    mesh.castShadow = look.castShadow;
    mesh.receiveShadow = look.receiveShadow;
    mesh.customDepthMaterial = depth;
    // chairs move, the sphere around them would grow stale
    mesh.frustumCulled = false;
    this.object.add(mesh);
    for (const [index, seat] of seats.entries()) seat.places.push({ mesh, index });
  }

  #join(edged: readonly { seat: Seat; lines: LineSegments }[]): void {
    if (!edged.length) return;
    let start = 0;
    for (const { seat, lines } of edged) {
      const local = (lines.geometry.getAttribute('position').array as Float32Array).slice();
      seat.edges = { start, local };
      start += local.length / 3;
    }
    const first = edged[0]!.lines;
    first.geometry = mergeGeometries(edged.map(({ lines }) => lines.geometry));
    first.frustumCulled = false;
    this.#lines = first;
    this.object.add(first);
  }

  #put({ anchor, places, edges }: Seat): void {
    const matrix = matrixOf(anchor);
    for (const { mesh, index } of places) {
      mesh.setMatrixAt(index, matrix);
      mesh.instanceMatrix.needsUpdate = true;
    }
    if (!edges) return;
    const { start, local } = edges;
    const attribute = this.#lines!.geometry.getAttribute('position') as BufferAttribute;
    const point = new Vector3();
    for (let index = 0; index < local.length / 3; index += 1) {
      point.fromArray(local, index * 3).applyMatrix4(matrix);
      attribute.setXYZ(start + index, point.x, point.y, point.z);
    }
    attribute.addUpdateRange(start * 3, local.length);
    attribute.needsUpdate = true;
  }
}
