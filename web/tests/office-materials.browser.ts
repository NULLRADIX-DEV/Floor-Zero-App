import {
  AmbientLight,
  BoxGeometry,
  BufferAttribute,
  BufferGeometry,
  InstancedMesh,
  LineSegments,
  Mesh,
  MeshStandardMaterial,
  OrthographicCamera,
  Scene,
  SkinnedMesh,
  Bone,
  Skeleton,
  DataTexture,
  WebGLRenderer,
  type Material,
} from 'three';
import { afterEach, describe, expect, it } from 'vitest';
import { paintContacts } from '../src/office/scene/contactMap';
import { Kit, type Light } from '../src/office/scene/kit';
import { LightMap } from '../src/office/scene/lightMap';
import { createMaterials, lit } from '../src/office/scene/materials';
import { unpack } from '../src/office/scene/packed';
import { createShared, mapTexture, sheet } from '../src/office/scene/shared';

let renderer: WebGLRenderer | null = null;
afterEach(() => {
  renderer?.dispose();
  renderer?.forceContextLoss();
  renderer = null;
});

function stage() {
  renderer = new WebGLRenderer();
  renderer.setSize(64, 64);
  const failed: string[] = [];
  renderer.debug.onShaderError = (gl, program, vertex, fragment) => {
    failed.push(
      [
        gl.getProgramInfoLog(program),
        gl.getShaderInfoLog(vertex),
        gl.getShaderInfoLog(fragment),
      ].join('\n'),
    );
  };
  const camera = new OrthographicCamera(-2, 2, 2, -2, 0.1, 20);
  camera.position.set(0, 0, 5);
  const scene = new Scene();
  scene.add(new AmbientLight());
  return { renderer, camera, scene, failed };
}

function geometry(): BufferGeometry {
  const box = new BoxGeometry();
  const count = box.getAttribute('position').count;
  for (const [name, size] of [
    ['color', 3],
    ['skinWeight', 4],
    ['t', 1],
    ['on', 1],
    ['e', 2],
  ] as const)
    box.setAttribute(name, new BufferAttribute(new Float32Array(count * size).fill(1), size));
  box.setAttribute('skinIndex', new BufferAttribute(new Uint16Array(count * 4), 4));
  return box;
}

const centre = () => {
  const gl = renderer!.getContext();
  const pixel = new Uint8Array(4);
  gl.readPixels(32, 32, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel);
  return [...pixel];
};

// one tone everywhere, so the place on the map does not matter
function filled(fill: string) {
  const canvas = new OffscreenCanvas(4, 4);
  const brush = canvas.getContext('2d')!;
  brush.fillStyle = fill;
  brush.fillRect(0, 0, 4, 4);
  return mapTexture(canvas);
}

// a wall piece at the height where lamps and screens shine
function wallPiece(tone: number) {
  const kit = new Kit();
  kit.box(0, 0.4, 0, 2, 1, 0.1, tone);
  return unpack(kit.finish().meshes[0]!.geometry);
}

function unlitStage() {
  const { renderer, camera, scene, failed } = stage();
  scene.clear();
  camera.position.y = 0.9;
  const shared = createShared();
  shared.lightMap.value = filled('rgb(0,0,0)');
  shared.contactMap.value = filled('rgb(0,0,0)');
  const materials = createMaterials(shared);
  const shade = () => {
    renderer.render(scene, camera);
    expect(failed).toEqual([]);
    return centre()[0]!;
  };
  return { renderer, camera, scene, shared, materials, shade };
}

describe('what the shaders read', () => {
  it('painted_light_is_read_and_reaches_people_less', () => {
    const { scene, shared, materials, shade } = unlitStage();
    const gain = (material: Material, map: string) => {
      scene.clear();
      scene.add(new Mesh(wallPiece(0.5), material));
      shared.lightMap.value = filled('rgb(0,0,0)');
      const before = shade();
      shared.lightMap.value = filled(map);
      return shade() - before;
    };
    expect(gain(materials.matte, 'rgb(255,0,0)')).toBeGreaterThan(30);
    const house = gain(materials.matte, 'rgb(0,255,0)');
    expect(house).toBeGreaterThan(30);
    expect(gain(materials.person, 'rgb(0,255,0)')).toBeLessThan(house * 0.6);
  });

  it('person_has_a_dark_body_of_its_own', () => {
    const { scene, shared, materials, shade } = unlitStage();
    shared.dots.value = 1;
    shared.zoom.value = 400;
    const body = new Mesh(wallPiece(0.5), materials.matte);
    scene.add(body);
    const house = shade();
    body.material = materials.person;
    expect(shade()).toBeGreaterThan(house + 8);
  });

  it('contact_shadow_darkens_the_floor', () => {
    const { camera, scene, shared, materials, shade } = unlitStage();
    camera.position.set(0, 5, 0);
    camera.up.set(0, 0, -1);
    camera.lookAt(0, 0, 0);
    shared.lightMap.value = filled('rgb(255,0,0)');
    const kit = new Kit();
    kit.plane(0, 0, 0, 2, 2, 0.5, { turn: [-Math.PI / 2, 0, 0] });
    scene.add(new Mesh(unpack(kit.finish().meshes[0]!.geometry), materials.matte));
    const open = shade();
    shared.contactMap.value = filled('rgb(255,255,255)');
    expect(shade()).toBeLessThan(open * 0.7);
  });

  it('other_rooms_get_dark', () => {
    const { scene, shared, materials, shade } = unlitStage();
    shared.dots.value = 1;
    shared.dim.value = 1;
    scene.add(new Mesh(wallPiece(0.9), materials.matte));
    const inside = shade();
    shared.room.value.set(10, 10, 20, 20);
    const outside = shade();
    expect(outside).toBeLessThan(20);
    expect(inside).toBeGreaterThan(outside + 10);
  });

  it('lines_go_in_the_dotted_view', () => {
    const { renderer, camera, scene, shared, materials } = unlitStage();
    const kit = new Kit();
    kit.line([-2, 0.9, 0], [2, 0.9, 0], 1);
    scene.add(new LineSegments(unpack(kit.finish().lines!), materials.line));
    const brightest = () => {
      renderer.render(scene, camera);
      const gl = renderer.getContext();
      const strip = new Uint8Array(8 * 4);
      gl.readPixels(32, 28, 1, 8, gl.RGBA, gl.UNSIGNED_BYTE, strip);
      return Math.max(...strip.filter((_, index) => index % 4 === 0));
    };
    expect(brightest()).toBeGreaterThan(100);
    shared.dots.value = 1;
    expect(brightest()).toBe(0);
  });

  it('arrays_are_dropped_after_the_upload', () => {
    const { camera, scene, materials, shade } = unlitStage();
    camera.position.y = 0;
    const kit = new Kit();
    kit.cone(0, 1, 0, 0.5, 1, 2);
    const cones = unpack(kit.finish().cones!.geometry, ['on']);
    scene.add(new Mesh(cones, materials.cone));
    shade();
    const left = (name: string) => cones.getAttribute(name).array.length;
    expect([left('position'), left('t'), cones.index!.array.length]).toEqual([0, 0, 0]);
    expect(left('on')).toBeGreaterThan(0);
  });
});

describe('materials', () => {
  it('every_material_compiles', () => {
    const { renderer, camera, scene, failed } = stage();
    const shared = createShared();
    const materials = createMaterials(shared);
    for (const [name, material] of Object.entries(materials)) {
      if (name === 'line') scene.add(new LineSegments(geometry(), material));
      else scene.add(new Mesh(geometry(), material));
    }
    scene.add(new InstancedMesh(geometry(), materials.matte, 2));
    const bone = new Bone();
    const body = new SkinnedMesh(geometry(), materials.person);
    body.add(bone);
    body.bind(new Skeleton([bone]));
    scene.add(body);
    const drawn = new DataTexture(new Uint8Array([128, 128, 128, 255]), 1, 1);
    drawn.needsUpdate = true;
    const floor = lit(new MeshStandardMaterial({ map: drawn }), shared);
    scene.add(new Mesh(geometry(), floor));
    renderer.render(scene, camera);
    expect(failed).toEqual([]);
    expect(renderer.info.programs!.length).toBeGreaterThanOrEqual(7);
  });

  it('dark_body_covers_what_is_behind', () => {
    const { renderer, camera, scene, failed } = stage();
    const shared = createShared();
    shared.dots.value = 1;
    const materials = createMaterials(shared);
    const kit = new Kit();
    kit.box(0, -1, 0, 2, 2, 0.1, 0.9);
    const front = new Mesh(unpack(kit.finish().meshes[0]!.geometry), materials.matte);
    const behind = new Mesh(new BoxGeometry(3, 3, 0.1), materials.glow);
    behind.geometry.setAttribute(
      'color',
      new BufferAttribute(
        new Float32Array(behind.geometry.getAttribute('position').count * 3).fill(1),
        3,
      ),
    );
    behind.position.z = -1;
    scene.add(behind);
    renderer.render(scene, camera);
    const alone = centre();
    scene.add(front);
    renderer.render(scene, camera);
    const [r, g, b] = centre();
    expect(failed).toEqual([]);
    expect(r).toBeLessThan(alone[0]!);
    expect(r).toBeLessThan(90);
    expect(g).toBe(r);
    expect(b).toBeGreaterThanOrEqual(r!);
  });

  it('cache_keys_keep_the_looks_apart', () => {
    const materials = createMaterials(createShared());
    const keys = (['matte', 'cloth', 'leaf', 'person'] as const).map((name) =>
      (materials[name] as Material).customProgramCacheKey(),
    );
    expect(new Set(keys).size).toBe(4);
  });
});

const lamp = (x: number, z: number, owner?: string): Light => ({
  x,
  z,
  radius: 1,
  strength: 1,
  channel: 'lamp',
  owner,
});

const texel = (canvas: OffscreenCanvas, x: number, z: number) =>
  [
    ...canvas
      .getContext('2d')!
      .getImageData((x - sheet.left) * sheet.perMetre, (z - sheet.back) * sheet.perMetre, 1, 1)
      .data,
  ].slice(0, 3);

describe('painted maps', () => {
  it('changed_lamp_repaints_only_its_place', () => {
    const canvas = new OffscreenCanvas(1, 1);
    const map = new LightMap(canvas, [lamp(5, 5, 'backend'), lamp(5.8, 5), lamp(20, 20)]);
    expect([canvas.width, canvas.height]).toEqual([sheet.width, sheet.height]);
    expect(map.paint()).toBe(true);
    const lit = texel(canvas, 5, 5);
    const neighbour = texel(canvas, 5.8, 5);
    expect(lit[1]).toBeGreaterThan(250);
    expect([lit[0], lit[2]]).toEqual([0, 0]);
    expect(map.paint()).toBe(false);

    const brush = canvas.getContext('2d')!;
    brush.globalCompositeOperation = 'source-over';
    brush.fillStyle = 'white';
    brush.fillRect((20 - sheet.left) * sheet.perMetre, (20 - sheet.back) * sheet.perMetre, 2, 2);
    map.set('backend', 0);
    expect(map.paint()).toBe(true);
    expect(texel(canvas, 20, 20)).toEqual([255, 255, 255]);
    expect(texel(canvas, 5, 5)[1]).toBeLessThan(lit[1]!);
    expect(texel(canvas, 5.8, 5)[1]).toBeGreaterThan(200);

    map.set('backend', 1);
    map.paint();
    expect(texel(canvas, 5, 5)).toEqual(lit);
    expect(texel(canvas, 5.8, 5)).toEqual(neighbour);
    map.set('backend', 1);
    expect(map.paint()).toBe(false);
  });

  it('light_ends_at_its_walls', () => {
    const canvas = new OffscreenCanvas(1, 1);
    const clip = { left: 0, back: 0, right: 7, front: 7 };
    new LightMap(canvas, [
      { x: 6.8, z: 3, radius: 2, strength: 1, channel: 'ceiling', clip },
    ]).paint();
    expect(texel(canvas, 6.6, 3)[0]).toBeGreaterThan(100);
    expect(texel(canvas, 7.2, 3)).toEqual([0, 0, 0]);
  });

  it('long_lamp_turns_like_its_piece', () => {
    const canvas = new OffscreenCanvas(1, 1);
    const long: Light = {
      x: 10,
      z: 10,
      radius: 1,
      stretch: 2.5,
      yaw: 0.5,
      strength: 1,
      channel: 'ceiling',
    };
    new LightMap(canvas, [long]).paint();
    const [along, across] = [1.5 * Math.cos(0.5), 1.5 * Math.sin(0.5)];
    expect(texel(canvas, 10 + along, 10 - across)[0]).toBeGreaterThan(20);
    expect(texel(canvas, 10 + along, 10 + across)[0]).toBe(0);
  });

  it('screen_light_has_its_own_channel', () => {
    const canvas = new OffscreenCanvas(1, 1);
    new LightMap(canvas, [{ ...lamp(5, 5), channel: 'screen' }]).paint();
    const [ceiling, lamps, screens] = texel(canvas, 5, 5);
    expect([ceiling, lamps]).toEqual([0, 0]);
    expect(screens).toBeGreaterThan(240);
  });

  it('contact_is_turned_and_soft', () => {
    const canvas = new OffscreenCanvas(1, 1);
    paintContacts(canvas, [{ x: 8, z: 8, width: 3, depth: 0.3, yaw: 0.5, shade: 1, soft: 0.1 }]);
    const [along, across] = [1.2 * Math.cos(0.5), 1.2 * Math.sin(0.5)];
    expect(texel(canvas, 8 + along, 8 - across)[0]).toBeGreaterThan(150);
    expect(texel(canvas, 8 + along, 8 + across)[0]).toBe(0);

    paintContacts(canvas, [{ x: 4, z: 4, width: 2, depth: 2, yaw: 0, shade: 1, soft: 0.4 }]);
    const edge = 4 + (2 + 0.4 * 0.6) / 2;
    expect(texel(canvas, edge + 0.07, 4)[0]).toBeGreaterThan(10);
    expect(texel(canvas, edge + 0.07, 4)[0]).toBeLessThan(120);
  });

  it('contacts_lie_under_the_footprints', () => {
    const canvas = new OffscreenCanvas(1, 1);
    paintContacts(canvas, [
      { x: 4, z: 4, width: 2, depth: 0.5, yaw: Math.PI / 2, shade: 0.8, soft: 0.2 },
    ]);
    expect(texel(canvas, 4, 4.8)[0]).toBeGreaterThan(150);
    expect(texel(canvas, 4.8, 4)).toEqual([0, 0, 0]);
  });

  it('map_textures_are_read_as_painted', () => {
    const texture = mapTexture(new OffscreenCanvas(4, 4));
    expect([texture.flipY, texture.generateMipmaps]).toEqual([false, false]);
  });
});
