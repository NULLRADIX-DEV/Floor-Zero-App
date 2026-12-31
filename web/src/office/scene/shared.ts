import {
  CanvasTexture,
  LinearFilter,
  SRGBColorSpace,
  Vector2,
  Vector4,
  type IUniform,
  type Texture,
} from 'three';
import { floorSize } from '../floor/rooms';

// one painted map covers the floor and a margin around it
const margin = 2;
const perMetre = 32;
export const sheet = {
  left: -margin,
  back: -margin,
  perMetre,
  width: (floorSize.width + margin * 2) * perMetre,
  height: (floorSize.depth + margin * 2) * perMetre,
} as const;

// what every shader reads, the scene writes it
export interface Shared {
  time: IUniform<number>; // seconds
  dots: IUniform<number>; // 0 solid, 1 dotted
  zoom: IUniform<number>; // css pixels per metre
  pixels: IUniform<number>; // point size of one metre at distance one
  room: IUniform<Vector4>; // left, back, right, front of the room in focus
  dim: IUniform<number>; // how dark the other rooms are
  lightMap: IUniform<Texture | null>;
  contactMap: IUniform<Texture | null>;
  mapPlace: IUniform<Vector2>;
  mapSize: IUniform<Vector2>; // metres
  bias: IUniform<number>; // pulls lines and lamps in front of their surface
}

export function createShared(): Shared {
  return {
    time: { value: 0 },
    dots: { value: 0 },
    zoom: { value: 40 },
    pixels: { value: 1 },
    room: { value: new Vector4(0, 0, floorSize.width, floorSize.depth) },
    dim: { value: 0 },
    lightMap: { value: null },
    contactMap: { value: null },
    mapPlace: { value: new Vector2(sheet.left, sheet.back) },
    mapSize: { value: new Vector2(sheet.width / perMetre, sheet.height / perMetre) },
    bias: { value: 0.0003 },
  };
}

// the names the shaders use
export const uniformsOf = (shared: Shared) => ({
  uTime: shared.time,
  uDots: shared.dots,
  uZoom: shared.zoom,
  uPixels: shared.pixels,
  uRoom: shared.room,
  uDim: shared.dim,
  uLightMap: shared.lightMap,
  uContactMap: shared.contactMap,
  uMapPlace: shared.mapPlace,
  uMapSize: shared.mapSize,
  uBias: shared.bias,
});

// a texture of a canvas the page draws once
export function drawnTexture(
  width: number,
  height: number,
  draw: (brush: CanvasRenderingContext2D) => void,
): CanvasTexture<HTMLCanvasElement> {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  draw(canvas.getContext('2d')!);
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.anisotropy = 8;
  return texture;
}

export function mapTexture(
  canvas: HTMLCanvasElement | OffscreenCanvas,
): CanvasTexture<HTMLCanvasElement | OffscreenCanvas> {
  const texture = new CanvasTexture<HTMLCanvasElement | OffscreenCanvas>(canvas);
  texture.flipY = false;
  texture.generateMipmaps = false;
  texture.minFilter = LinearFilter;
  return texture;
}
