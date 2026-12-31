import {
  ACESFilmicToneMapping,
  Box3,
  Color,
  Group,
  LineSegments,
  Mesh,
  MeshDepthMaterial,
  PCFShadowMap,
  PerspectiveCamera,
  Scene,
  SRGBColorSpace,
  WebGLRenderer,
  type Material,
  type Object3D,
} from 'three';
import { spreads } from '../src/office/camera/shots';
import { paintContacts } from '../src/office/scene/contactMap';
import { night } from '../src/office/scene/effects/daylight';
import { Kit, type Light, type Part, type ScreenPlace } from '../src/office/scene/kit';
import { LightMap } from '../src/office/scene/lightMap';
import { createMaterials, type Materials } from '../src/office/scene/materials';
import { listed, partObjects } from '../src/office/scene/partObjects';
import { createShared, mapTexture } from '../src/office/scene/shared';
import { Sun } from '../src/office/scene/sun';
import type { Lens } from '../src/office/views/view';
import { atlasTexture, screenMaterial } from '../src/office/scene/surfaces/screenMaterial';
import { ScreenMesh } from '../src/office/scene/surfaces/screenMesh';
import { flat } from './surfaces';
import { poseSecond } from './crowd';
import type { Stage } from './framing';

const depth = new MeshDepthMaterial();

export const meshesOf = (part: Part, materials: Materials): Group =>
  new Group().add(...listed(partObjects(part, materials, depth)));

export const boundsOf = (subject: Object3D): Box3 => new Box3().setFromObject(subject);

// near and far as in the reference, whatever the spread of the lens
export function aim(camera: PerspectiveCamera, lens: Lens): void {
  const { x, y, z, distance, azimuth, polar, spread } = lens;
  const solid = (distance * spread) / spreads.solid;
  const flat = Math.sin(polar) * distance;
  camera.fov = (Math.atan(spread) * 360) / Math.PI;
  camera.aspect = innerWidth / innerHeight;
  camera.near = Math.max(0.15, solid * 0.12, distance - 75);
  camera.far = Math.max(260, distance + 120);
  camera.position.set(
    x + Math.sin(azimuth) * flat,
    y + Math.cos(polar) * distance,
    z + Math.cos(azimuth) * flat,
  );
  camera.lookAt(x, y, z);
  camera.updateProjectionMatrix();
}

// one part alone, with the light, ground and camera of the reference
export class Stand {
  readonly canvas = document.createElement('canvas');
  readonly materials: Materials;
  #shared = createShared();
  #renderer: WebGLRenderer;
  #camera = new PerspectiveCamera();
  #scene = new Scene();
  #shown = new Group();
  #lightCanvas = document.createElement('canvas');
  #screenLook: Material | null = null;

  constructor() {
    this.#renderer = new WebGLRenderer({
      canvas: this.canvas,
      antialias: true,
      powerPreference: 'high-performance',
    });
    this.#renderer.toneMapping = ACESFilmicToneMapping;
    this.#renderer.toneMappingExposure = 1.85;
    this.#renderer.shadowMap.enabled = true;
    this.#renderer.shadowMap.type = PCFShadowMap;
    this.#scene.background = new Color().setRGB(12 / 255, 12 / 255, 13 / 255, SRGBColorSpace);
    const sun = new Sun();
    sun.set(night);
    this.#scene.add(...sun.objects, this.#shown);
    const contacts = document.createElement('canvas');
    paintContacts(contacts, []);
    this.#shared.contactMap.value = mapTexture(contacts);
    this.materials = createMaterials(this.#shared);
    this.#shared.time.value = poseSecond;
  }

  // every screen switched on, as if somebody sat there
  screens(places: readonly ScreenPlace[]): Object3D {
    this.#screenLook ??= screenMaterial(atlasTexture(flat('screens')), this.#shared);
    const mesh = new ScreenMesh(places, this.#screenLook);
    for (const { owner } of places) if (owner !== null) mesh.set(owner, true);
    mesh.step(100);
    return mesh.front;
  }

  show(subject: Object3D, stage: Stage, painted: readonly Light[]): void {
    this.#clear();
    this.#shown.add(subject, this.#ground(stage.ground));
    new LightMap(this.#lightCanvas, painted).paint();
    this.#shared.lightMap.value?.dispose();
    this.#shared.lightMap.value = mapTexture(this.#lightCanvas);
    this.#aim(stage);
    this.#renderer.setSize(innerWidth, innerHeight, false);
    this.#renderer.render(this.#scene, this.#camera);
  }

  #clear(): void {
    this.#shown.traverse((child) => {
      if (child instanceof Mesh || child instanceof LineSegments) child.geometry.dispose();
    });
    this.#shown.clear();
  }

  #ground({ x, y, z, size }: Stage['ground']): Group {
    const kit = new Kit();
    kit.box(x, y - 0.02, z, size, 0.02, size, 0.2);
    return meshesOf(kit.finish(), this.materials);
  }

  #aim(stage: Stage): void {
    const spread = spreads.solid;
    aim(this.#camera, { ...stage, spread });
    const { distance } = stage;
    this.#shared.pixels.value = innerHeight / (2 * spread);
    this.#shared.zoom.value = innerHeight / (2 * spread * distance);
  }
}
