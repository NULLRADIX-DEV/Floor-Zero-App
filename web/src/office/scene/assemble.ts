import type { Material, Object3D, Scene } from 'three';
import { randomOf } from '../random';
import type { OfficePlan } from '../state';
import { Boards } from './boards';
import { contactTexture } from './contactMap';
import { createCity } from './effects/city';
import type { Daylight } from './effects/daylight';
import type { Effect } from './effects/effect';
import { createGround } from './effects/ground';
import { createMemoryLights } from './effects/memoryLights';
import { createRacks } from './effects/racks';
import { createStreams } from './effects/streams';
import { floorMesh } from './floorMesh';
import { Lamps } from './lamps';
import type { Materials } from './materials';
import { Movers } from './movers';
import { listed, partObjects } from './partObjects';
import type { Shared } from './shared';
import type { Stage } from './stage';
import { Sun } from './sun';
import type { BoardNumbers } from './surfaces/numberBoard';
import { atlasTexture, screenMaterial } from './surfaces/screenMaterial';
import { ScreenMesh } from './surfaces/screenMesh';
import { drawScreens } from './surfaces/screens';
import type { OfficeParts } from './workshop';

const atlasSize = { width: 1536, height: 1152 };

// everything that exists only while the graphics context does
export interface Built {
  sun: Sun;
  lamps: Lamps;
  movers: Movers;
  city: ReturnType<typeof createCity>;
  streams: ReturnType<typeof createStreams>;
  memory: ReturnType<typeof createMemoryLights>;
  effects: Effect[];
  boards: Boards;
  screens: ScreenMesh;
}

// where the office is put up and what it starts with
export interface Stand {
  scene: Scene;
  shared: Shared;
  materials: Materials;
  depth: Material;
  stage: Stage;
  bodies: Object3D;
  day: Daylight;
  boards: [OfficePlan | null, BoardNumbers];
  free(...steps: (() => void)[]): void;
  current(): boolean; // false once the graphics context is lost
}

// the workshop's parts become meshes, one step per frame
export async function assemble(office: OfficeParts, stand: Stand): Promise<Built | null> {
  const { scene, shared, materials, depth, stage, free, current } = stand;
  const bring = async (make: () => readonly Object3D[]) =>
    current() && (await stage.bring(make, scene, true)) && current();

  const sun = new Sun();
  sun.set(stand.day);
  scene.add(...sun.objects);
  free(() => sun.dispose());
  shared.contactMap.value = contactTexture();
  free(() => shared.contactMap.value?.dispose());

  const standing = partObjects(office.standing, materials, depth);
  const screenCanvas = document.createElement('canvas');
  screenCanvas.width = atlasSize.width;
  screenCanvas.height = atlasSize.height;
  drawScreens(
    screenCanvas.getContext('2d')!,
    atlasSize.width,
    atlasSize.height,
    randomOf('screens'),
  );
  const atlas = atlasTexture(screenCanvas);
  const glass = screenMaterial(atlas, shared);
  const screens = new ScreenMesh(office.standing.screens, glass);
  free(() => {
    screens.dispose();
    glass.dispose();
    atlas.dispose();
  });

  const lamps = new Lamps({
    lights: office.standing.lights,
    cones: standing.cones
      ? [{ spans: office.standing.cones!.spans, geometry: standing.cones.geometry }]
      : [],
    screens,
    places: office.standing.screens,
  });
  shared.lightMap.value = lamps.texture;
  free(() => lamps.texture.dispose());

  const city = createCity(shared);
  const ground = createGround(shared);
  const streams = createStreams(shared);
  const memory = createMemoryLights(shared, office.standing.tips);
  const racks = createRacks(shared, office.standing.leds);
  const effects = [city, ground, streams, memory, racks];
  free(...effects.map((effect) => () => effect.destroy()));

  if (!(await bring(() => [city.object, ground.object]))) return null;
  const floor = floorMesh(shared);
  free(() => {
    floor.geometry.dispose();
    floor.material.map!.dispose();
    floor.material.dispose();
  });
  if (!(await bring(() => [floor]))) return null;
  for (const object of listed(standing)) {
    free(() => object.geometry.dispose());
    if (!(await bring(() => [object]))) return null;
  }
  const movers = new Movers(office.movable, materials, depth);
  free(() => movers.destroy());
  if (!(await bring(() => movers.objects))) return null;
  const boards = new Boards(shared);
  boards.show(...stand.boards);
  free(() => boards.dispose());
  if (!(await bring(() => [screens.front, screens.back, ...boards.objects]))) return null;
  const rest = [streams, memory, racks].map((effect) => effect.object);
  if (!(await bring(() => [...rest, stand.bodies]))) return null;

  return { sun, lamps, movers, city, streams, memory, effects, boards, screens };
}
