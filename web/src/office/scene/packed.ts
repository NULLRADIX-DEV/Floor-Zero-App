import { BufferAttribute, BufferGeometry, type TypedArray } from 'three';

export interface PackedAttribute {
  name: string;
  array: TypedArray;
  size: number;
  normalized: boolean;
}

export interface Packed {
  index: TypedArray | null;
  attributes: readonly PackedAttribute[];
}

function packNormals(normals: BufferGeometry['attributes'][string]): PackedAttribute {
  const array = new Int8Array(normals.count * 4);
  for (let index = 0; index < normals.count; index += 1) {
    array[index * 4] = Math.round(normals.getX(index) * 127);
    array[index * 4 + 1] = Math.round(normals.getY(index) * 127);
    array[index * 4 + 2] = Math.round(normals.getZ(index) * 127);
  }
  return { name: 'normal', array, size: 4, normalized: true };
}

export function pack(geometry: BufferGeometry): Packed {
  return {
    index: geometry.index?.array ?? null,
    attributes: Object.entries(geometry.attributes).map(([name, attribute]) =>
      name === 'normal'
        ? packNormals(attribute)
        : {
            name,
            array: attribute.array as TypedArray,
            size: attribute.itemSize,
            normalized: attribute.normalized,
          },
    ),
  };
}

function dropArray(this: BufferAttribute) {
  this.array = new Uint8Array(0);
}

// the arrays of all but the kept attributes are gone once the graphics card has them
export function unpack(packed: Packed, keep: readonly string[] = []): BufferGeometry {
  const geometry = new BufferGeometry();
  if (packed.index) geometry.setIndex(new BufferAttribute(packed.index, 1).onUpload(dropArray));
  for (const { name, array, size, normalized } of packed.attributes) {
    const attribute = new BufferAttribute(array, size, normalized);
    if (!keep.includes(name)) attribute.onUpload(dropArray);
    geometry.setAttribute(name, attribute);
  }
  geometry.computeBoundingSphere();
  return geometry;
}

function collect(value: unknown, found: Set<ArrayBufferLike>): void {
  if (ArrayBuffer.isView(value)) found.add(value.buffer);
  else if (typeof value === 'object' && value !== null)
    for (const inner of Object.values(value)) collect(inner, found);
}

// every buffer in a message, to hand over instead of copying
export function buffersOf(message: unknown): ArrayBuffer[] {
  const found = new Set<ArrayBufferLike>();
  collect(message, found);
  return [...found] as ArrayBuffer[];
}
