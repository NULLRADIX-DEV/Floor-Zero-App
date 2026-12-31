import {
  PerspectiveCamera,
  Scene,
  WebGLRenderer,
  type Object3D,
  type Points,
  type ShaderMaterial,
  type SkinnedMesh,
} from 'three';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { buildBody } from '../src/office/figure/body/body';
import { FigureMesh } from '../src/office/figure/figureMesh';
import { createMaterials } from '../src/office/scene/materials';
import { OfficeScene } from '../src/office/scene/scene';
import { createShared } from '../src/office/scene/shared';
import { roomOf } from '../src/office/floor/rooms';
import { night } from '../src/office/scene/effects/daylight';
import {
  createWorkshop,
  installed,
  installedMakers,
  type Builders,
} from '../src/office/scene/workshop';
import type { Workshop } from '../src/office/scene/workshopClient';
import type { Figure } from '../src/office/sim/shapes';
import { bodyDots } from '../src/office/views/dots/body';
import { Cloud, drawCount, drawSteps } from '../src/office/views/dots/cloud';
import { dotsView, type DottedView } from '../src/office/views/dots/dots';
import { DottedPerson } from '../src/office/views/dots/person';
import { DotPoints } from '../src/office/views/dots/points';
import { createDotShaders } from '../src/office/views/dots/shaders';
import type { Frame } from '../src/office/views/view';
import { companyWith, frameOf } from './support/officeCompany';
import { figureOf, look, overviewCamera, testBuilders } from './support/officeScene';

const width = 640;
const height = 360;

let cleanUp: (() => void)[] = [];
const errors: string[] = [];
afterEach(() => {
  for (const step of cleanUp.splice(0).reverse()) step();
  errors.length = 0;
});

function watch(renderer: WebGLRenderer): void {
  renderer.debug.onShaderError = (gl, program) => {
    errors.push(gl.getProgramInfoLog(program) ?? 'no log');
  };
}

function coloursOf(renderer: WebGLRenderer): number[][] {
  const gl = renderer.getContext();
  const pixels = new Uint8Array(width * height * 4);
  gl.readPixels(0, 0, width, height, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  return Array.from({ length: width * height }, (_, at) => [...pixels.slice(at * 4, at * 4 + 3)]);
}

// brightness of every pixel, read right after drawing
function picture(renderer: WebGLRenderer): number[] {
  const gl = renderer.getContext();
  const pixels = new Uint8Array(width * height * 4);
  gl.readPixels(0, 0, width, height, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  return Array.from({ length: width * height }, (_, index) => pixels[index * 4 + 1]!);
}

const bright = (pixels: readonly number[]) => pixels.filter((value) => value > 60).length;

const difference = (first: readonly number[], second: readonly number[]) =>
  first.reduce((sum, value, index) => sum + Math.abs(value - second[index]!), 0) / first.length;

function workshop(builders: Builders = testBuilders): Workshop {
  const perform = createWorkshop(builders, installedMakers());
  return {
    office: async () => perform({ type: 'office' }),
    dots: async () => perform({ type: 'dots' }),
    figure: async (figureLook: Figure['look'], seedKey: string) =>
      perform({ type: 'figure', look: figureLook, seedKey }),
    figureDots: async (seedKey: string) => perform({ type: 'figureDots', seedKey }),
  } as unknown as Workshop;
}

const skinned = (scene: Object3D): SkinnedMesh[] => {
  const found: SkinnedMesh[] = [];
  scene.traverse((one) => {
    if ((one as SkinnedMesh).isSkinnedMesh) found.push(one as SkinnedMesh);
  });
  return found;
};

async function open(
  figures: readonly Figure[] = [figureOf('backend', 17, 8)],
  builders?: Builders,
) {
  const office = new OfficeScene(document.createElement('canvas'), workshop(builders));
  watch(office.renderer);
  office.size(width, height, 1);
  cleanUp.push(() => office.destroy());
  await office.load();
  office.people(figures);
  await office.arrived();
  const camera = overviewCamera();
  let view: DottedView;
  const show = (over: Partial<Frame> = {}, shown = figures) => {
    const frame = frameOf(companyWith(...shown), { zoom: 30, ...over });
    office.step(frame);
    view.step(frame);
    office.draw(camera);
    return picture(office.renderer);
  };
  // ready, with most points still on their way to the graphics card
  const start = async () => {
    view = dotsView(office);
    cleanUp.push(() => view.destroy());
    await view.ready;
    return view;
  };
  const enter = async () => {
    await start();
    // what is not on the graphics card yet comes one a frame
    while (view.news()) show();
    return view;
  };
  return { office, show, start, enter };
}

const pointsOfPeople = (office: OfficeScene) =>
  skinned(office.three).flatMap((mesh) =>
    mesh.parent!.children.filter((one) => (one as Points).isPoints),
  );

// one person alone in front of a close camera
function stage() {
  const renderer = new WebGLRenderer();
  renderer.setSize(width, height);
  watch(renderer);
  const shared = createShared();
  shared.dots.value = 1;
  shared.zoom.value = 500;
  const shaders = createDotShaders(shared);
  shaders.dots.uView.value.set(width, height);
  const scene = new Scene();
  const camera = new PerspectiveCamera(30, width / height, 0.1, 50);
  camera.position.set(0, 1.1, 5);
  camera.lookAt(0, 1.1, 0);
  cleanUp.push(() => {
    renderer.dispose();
    renderer.forceContextLoss();
  });
  const draw = () => {
    renderer.render(scene, camera);
    return picture(renderer);
  };
  const body = () => {
    const materials = createMaterials(shared);
    const mesh = new FigureMesh({ body: buildBody(look, '1') }, materials.person);
    mesh.place(figureOf('1', 0, 0));
    scene.add(mesh.object);
    return mesh;
  };
  return { renderer, shared, shaders, scene, draw, body };
}

const middleHeight = (pixels: readonly number[]) => {
  let sum = 0;
  let count = 0;
  pixels.forEach((value, index) => {
    if (value <= 30) return;
    sum += Math.floor(index / width);
    count += 1;
  });
  return sum / count;
};

describe('dotted view', () => {
  it('furniture_becomes_points', async () => {
    const perform = workshop();
    await perform.office();
    const clouds = await perform.dots();
    expect(Object.keys(clouds)).toEqual(
      expect.arrayContaining(['standing', 'chair:backend', 'bag:bag']),
    );
    const at = (zoom: number) =>
      Object.values(clouds).reduce((sum, cloud) => {
        const shade = cloud.attributes.find((one) => one.name === 'look')!.array as Uint8Array;
        return sum + drawCount(drawSteps(shade), zoom);
      }, 0);
    expect(at(14)).toBeGreaterThan(10_000);
    expect(at(14)).toBeLessThan(1_000_000);
    expect(at(200)).toBeGreaterThan(at(14));
  });

  it('dotted_view_draws_without_shader_errors', async () => {
    const { office, show, enter } = await open();
    const view = await enter();
    view.share(1);
    const shown = show();
    expect(errors).toEqual([]);
    expect(bright(shown)).toBeGreaterThan(2000);
    expect(pointsOfPeople(office)).toHaveLength(1);
    expect(office.materials.glass.visible).toBe(false);
    expect(office.screens!.back.visible).toBe(true);
  });

  it('points_follow_the_bones', async () => {
    const { shaders, draw, body } = stage();
    const figure = body();
    const skin = figure.object.children.find((one) => (one as SkinnedMesh).isSkinnedMesh)!;
    const cloud = bodyDots(buildBody(look, '1'), '1');
    const person = new DottedPerson('1', figure, shaders, {
      figureDots: async () => cloud,
    } as unknown as Workshop);
    await person.ready;
    person.show(true);
    person.zoom(500);
    person.step(1, false, 0, false);
    // only the points are left, so the bones are moved by hand
    skin.visible = false;
    const moved = () => {
      figure.object.updateMatrixWorld(true);
      (skin as SkinnedMesh).skeleton.update();
      return draw();
    };
    const standing = moved();
    figure.bones[0]!.position.y += 0.4;
    const lifted = moved();
    expect(errors).toEqual([]);
    expect(bright(standing)).toBeGreaterThan(500);
    // rows count from the bottom
    expect(middleHeight(lifted)).toBeGreaterThan(middleHeight(standing) + 20);
  });

  it('dark_bodies_hide_what_is_behind', () => {
    const { shaders, scene, draw, body } = stage();
    const wall = new Cloud();
    for (let x = -0.1; x < 0.1; x += 0.01)
      for (let y = 1.15; y < 1.3; y += 0.01) wall.add(x, y, -1, 0, 0, 0, 1.9, 2, 0, 0);
    const points = new DotPoints(wall.pack(), shaders.still);
    points.zoom(100);
    scene.add(points.object);
    const wallAlone = draw();
    scene.remove(points.object);
    body();
    const bodyAlone = draw();
    scene.add(points.object);
    expect(bright(wallAlone)).toBeGreaterThan(100);
    expect(difference(draw(), bodyAlone)).toBe(0);
    expect(errors).toEqual([]);
  });

  it('half_way_can_turn_round', async () => {
    const { show, enter } = await open();
    const view = await enter();
    const at = (share: number) => {
      view.share(share);
      return show({ motion: false });
    };
    const steps = [0, 0.1, 0.2, 0.3, 0.4];
    const up = steps.map(at);
    const down = [...steps].reverse().map(at).reverse();
    steps.forEach((_, index) => expect(difference(up[index]!, down[index]!)).toBe(0));
    expect(difference(up[4]!, up[0]!)).toBeGreaterThan(0.5);
    for (let index = 1; index < up.length; index += 1)
      expect(difference(up[index]!, up[index - 1]!)).toBeLessThan(difference(up[4]!, up[0]!));
  });

  it('new_person_gets_points', async () => {
    const first = figureOf('backend', 17, 8);
    const second = figureOf('frontend', 19, 8);
    const { office, show, enter } = await open([first]);
    const view = await enter();
    view.share(1);
    show();
    expect(pointsOfPeople(office)).toHaveLength(1);
    office.people([first, second]);
    await office.arrived();
    show({}, [first, second]);
    await expect.poll(() => pointsOfPeople(office).length).toBe(2);
    office.people([second]);
    show({}, [second]);
    expect(pointsOfPeople(office)).toHaveLength(1);
  });

  it('motion_off_keeps_every_point_still', async () => {
    const { show, enter } = await open();
    const view = await enter();
    view.share(1);
    const still = (time: number, x: number) =>
      show({ motion: false, time, pointer: { x, y: 200 } });
    expect(difference(still(1, 100), still(9, 320))).toBe(0);
  });

  it('nothing_flickers_while_nobody_moves', async () => {
    const { office, show, enter } = await open();
    const view = await enter();
    view.share(1);
    // screens and boards may move their pictures
    const second = (time: number) => {
      office.screens!.front.visible = office.screens!.back.visible = false;
      return show({ time, seconds: 0 });
    };
    second(1);
    expect(difference(second(1), second(2))).toBe(0);
  });

  it('dotted_picture_keeps_to_the_palette', async () => {
    const figure = figureOf('backend', 17, 8);
    const { office, show, enter } = await open([figure], installed());
    const view = await enter();
    view.share(1);
    office.send('backend', 'backend');
    for (const [zoom, level] of [
      [14, null],
      [60, roomOf('dev')],
      [400, null],
    ] as const) {
      show({ zoom, room: level, time: 1 });
      show({ zoom, room: level, time: 2 });
      const colours = coloursOf(office.renderer);
      expect(colours.filter(([r, g, b]) => r! < 12 || g! < 12 || b! < 13)).toEqual([]);
      expect(colours.filter(([r, g, b]) => r! > 250 || g! > 250 || b! > 251)).toEqual([]);
      expect(colours.filter(([r, , b]) => b! - r! < 0 || b! - r! > 7)).toEqual([]);
    }
  });

  it('ground_outside_the_house_is_the_void', async () => {
    const { office, show, enter } = await open();
    const view = await enter();
    view.share(1);
    office.daylight({ ...night, sky: 0.075 });
    show({ time: 1 });
    // the upper left corner looks past the floor
    expect(coloursOf(office.renderer)[width * (height - 1)]).toEqual([12, 12, 13]);
  });

  it('first_change_has_nothing_left_to_prepare', async () => {
    const { office, show, enter } = await open();
    const view = await enter();
    const { info } = office.renderer;
    const [geometries, programs] = [info.memory.geometries, info.programs!.length];
    view.share(1);
    show({ time: 1 });
    expect(info.programs!.length).toBe(programs);
    // the back of the screens
    expect(info.memory.geometries).toBeLessThanOrEqual(geometries + 1);
  });

  const three = [figureOf('backend', 17, 8), figureOf('frontend', 19, 8), figureOf('qa', 21, 8)];
  const officeClouds = (office: OfficeScene) => {
    const found: Points[] = [];
    office.three.traverse((one) => {
      const points = one as Points;
      if (
        points.isPoints &&
        points.geometry.attributes.look &&
        !(one.parent as Object3D & { children: SkinnedMesh[] }).children.some(
          (child) => (child as SkinnedMesh).isSkinnedMesh,
        )
      )
        found.push(points);
    });
    return found;
  };
  async function fresh() {
    const bench = await open(three);
    return { ...bench, view: await bench.start() };
  }

  it('points_go_to_the_card_one_a_frame', async () => {
    const { office, show, view } = await fresh();
    let steps = 0;
    show({}, three);
    for (let frame = 0; frame < 40 && view.news(); frame += 1) {
      const before = office.renderer.info.memory.geometries;
      show({}, three);
      const sent = office.renderer.info.memory.geometries - before;
      expect(sent).toBeLessThanOrEqual(1);
      steps += sent;
    }
    expect(steps).toBeGreaterThan(5);
  });

  it('pieces_show_together_once_all_are_sent', async () => {
    const { office, show, view } = await fresh();
    view.share(1);
    const there = () =>
      (officeClouds(office)[0] as Points<Points['geometry'], ShaderMaterial>).material.uniforms
        .uThere!.value as number;
    const sent = () => officeClouds(office).every((one) => one.visible);
    const seen: number[] = [];
    let waited = 0;
    show({}, three);
    while (!sent()) {
      expect(there()).toBe(0);
      waited += 1;
      show({}, three);
    }
    while (view.news()) {
      show({}, three);
      seen.push(there());
    }
    expect(waited).toBeGreaterThan(3);
    expect(seen.at(-1)).toBeGreaterThan(0.98);
    // it swells, it does not jump
    seen.forEach((value, index) => expect(value - (seen[index - 1] ?? 0)).toBeLessThan(0.2));
  });

  it('the_first_points_wait_for_their_shader', async () => {
    const { office } = await open(three);
    const asked: Object3D[] = [];
    vi.spyOn(office, 'prepare').mockImplementation((object) => {
      asked.push(object);
      return new Promise(() => {});
    });
    const view = dotsView(office);
    cleanUp.push(() => view.destroy());
    await expect.poll(() => asked.length).toBeGreaterThan(0);
    expect((asked[0] as Points).isPoints).toBe(true);
    expect(officeClouds(office)).toEqual([]);
  });

  // the person the view draws, and how bright and how wide they are
  async function messaged(motion: boolean) {
    const figures = [figureOf('backend', 17, 8)];
    const bench = await open(figures);
    const view = await bench.enter();
    view.share(1);
    const close = () => bench.show({ motion, time: 1, seconds: 1 / 60, zoom: 200 });
    for (let frame = 0; frame < 90; frame += 1) close();
    const uniforms = (pointsOfPeople(bench.office)[0] as Points<Points['geometry'], ShaderMaterial>)
      .material.uniforms;
    view.burst('backend');
    const glow: number[] = [];
    for (let frame = 0; frame < 120; frame += 1) {
      close();
      glow.push(uniforms.glow!.value as number);
    }
    return { glow, uniforms };
  }

  it('message_brightens_its_person_softly_and_goes_again', async () => {
    const { glow } = await messaged(true);
    const peak = Math.max(...glow);
    expect(peak).toBeGreaterThan(0.6);
    expect(peak).toBeLessThanOrEqual(1.01);
    expect(glow[0]).toBeLessThan(0.3);
    expect(glow.at(-1)).toBeLessThan(0.02);
    for (let index = 1; index < glow.length; index += 1)
      expect(Math.abs(glow[index]! - glow[index - 1]!)).toBeLessThan(0.3);
  });

  it('message_without_motion_leaves_the_person_as_it_is', async () => {
    const { glow } = await messaged(false);
    expect(Math.max(...glow)).toBe(0);
  });

  it('message_keeps_the_person_whole', () => {
    const { shaders, draw, body } = stage();
    const figure = body();
    const skin = figure.object.children.find((one) => (one as SkinnedMesh).isSkinnedMesh)!;
    const cloud = bodyDots(buildBody(look, '1'), '1');
    const person = new DottedPerson('1', figure, shaders, {
      figureDots: async () => cloud,
    } as unknown as Workshop);
    return person.ready.then(() => {
      person.show(true);
      person.zoom(500);
      person.step(1, false, 0, false);
      skin.visible = false;
      figure.object.updateMatrixWorld(true);
      (skin as SkinnedMesh).skeleton.update();
      const still = draw();
      person.burst();
      for (let frame = 0; frame < 12; frame += 1) person.step(1, false, 1 / 60, true);
      const told = draw();
      // nothing lights where nothing was, and the whole gets brighter
      expect(told.filter((value, index) => value > 60 && still[index]! <= 12)).toEqual([]);
      const sum = (pixels: number[]) => pixels.reduce((all, value) => all + value, 0);
      expect(sum(told)).toBeGreaterThan(sum(still) * 1.02);
    });
  });

  // a sheet of points at some distance, and the mean tone where it lies
  function sheet(zoom: number) {
    const { renderer, shared, shaders, scene } = stage();
    shared.zoom.value = zoom;
    const camera = new PerspectiveCamera(30, width / height, 0.1, 500);
    camera.position.set(0, 0, height / 2 / zoom / Math.tan((15 * Math.PI) / 180));
    const cloud = new Cloud();
    for (let x = -4; x < 4; x += 0.1)
      for (let y = -4; y < 4; y += 0.1) cloud.add(x, y, 0, 0, 0, 0, 0.5, 1.3, 0, 2);
    const points = new DotPoints(cloud.pack(), shaders.still);
    points.zoom(zoom);
    scene.add(points.object);
    renderer.render(scene, camera);
    const pixels = picture(renderer);
    const half = Math.floor(3.5 * zoom);
    let sum = 0;
    let count = 0;
    for (let row = height / 2 - half; row < height / 2 + half; row += 1)
      for (let column = width / 2 - half; column < width / 2 + half; column += 1) {
        sum += pixels[row * width + column]!;
        count += 1;
      }
    return sum / count;
  }

  it('a_small_picture_keeps_its_tones', () => {
    const near = sheet(23.5);
    const far = sheet(7);
    expect(far).toBeGreaterThan(near * 0.75);
    expect(far).toBeLessThan(near * 1.25);
  });

  it('destroy_frees_everything', async () => {
    const { office, show, enter } = await open();
    const camera = overviewCamera();
    office.step(frameOf(companyWith(figureOf('backend', 17, 8))));
    office.draw(camera);
    const { memory } = office.renderer.info;
    const before = memory.geometries;
    const view = await enter();
    view.share(1);
    show();
    expect(memory.geometries).toBeGreaterThan(before);
    view.destroy();
    office.draw(camera);
    expect(memory.geometries).toBeLessThanOrEqual(before + 1); // the back of the screens
    expect(office.shared.dots.value).toBe(0);
    expect(office.materials.glass.visible).toBe(true);
  });
});
