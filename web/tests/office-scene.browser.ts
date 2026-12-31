import {
  Matrix4,
  Vector3,
  type BufferAttribute,
  type DirectionalLight,
  type InstancedMesh,
  type InterleavedBufferAttribute,
  type Mesh,
  type MeshBasicMaterial,
  type Object3D,
  type SkinnedMesh,
} from 'three';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { pieces } from '../src/office/floor/pieces';
import { OfficeScene } from '../src/office/scene/scene';
import { sheet } from '../src/office/scene/shared';
import { Workshop } from '../src/office/scene/workshopClient';
import type { Company, Figure } from '../src/office/sim/shapes';
import { solidView } from '../src/office/views/solid/solid';
import { companyWith, frameOf } from './support/officeCompany';
import { figureOf, overviewCamera, testBuilders, workshopOf } from './support/officeScene';

const numbers = { working: 3, waiting: 1, archive: 0, pause: 2, doneToday: 4, needsYou: 1 };
const desk = pieces.find((piece) => piece.kind === 'desk' && piece.id === 'backend')!;
const camera = overviewCamera();

let scene: OfficeScene | null = null;
let workshop: Workshop | null = null;
const errors: string[] = [];
afterEach(() => {
  scene?.destroy();
  scene = null;
  workshop?.close();
  workshop = null;
  errors.length = 0;
});

function open(source: Workshop = workshopOf(testBuilders)): OfficeScene {
  const canvas = document.createElement('canvas');
  scene = new OfficeScene(canvas, source);
  scene.renderer.debug.onShaderError = (gl, program) => {
    errors.push(gl.getProgramInfoLog(program) ?? 'no log');
  };
  scene.size(640, 360, 1);
  return scene;
}

function show(office: OfficeScene, company: Company, seconds = 0): void {
  office.step(frameOf(company, { seconds }));
  office.draw(camera);
}

const frames = (count: number) =>
  new Promise<void>((done) => {
    const next = (left: number) => (left ? requestAnimationFrame(() => next(left - 1)) : done());
    next(count);
  });

// how many grey values the picture has, read right after drawing
function greys(office: OfficeScene): number {
  const gl = office.renderer.getContext();
  const pixels = new Uint8Array(640 * 360 * 4);
  gl.readPixels(0, 0, 640, 360, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  return new Set(pixels.filter((_, index) => index % 4 === 1)).size;
}

function lampLight(office: OfficeScene): number {
  const canvas = office.shared.lightMap.value!.image as HTMLCanvasElement;
  const at = (metres: number, from: number) => (metres - from) * sheet.perMetre;
  return canvas.getContext('2d')!.getImageData(at(desk.x, sheet.left), at(desk.z, sheet.back), 1, 1)
    .data[1]!;
}

const named = <T extends Object3D>(office: OfficeScene, name: string) =>
  office.three.getObjectByName(name) as T;

const bodies = (office: OfficeScene) => {
  const found: string[] = [];
  office.three.traverse((one) => {
    if ((one as { isSkinnedMesh?: boolean }).isSkinnedMesh) found.push(one.uuid);
  });
  return found;
};

const chairMeshes = (office: OfficeScene) =>
  named(office, 'chairs').children.filter(
    (one) => (one as InstancedMesh).isInstancedMesh,
  ) as InstancedMesh[];

function chairsNear(office: OfficeScene, x: number, z: number): number {
  const matrix = new Matrix4();
  const place = new Vector3();
  return chairMeshes(office)
    .flatMap((mesh) =>
      Array.from({ length: mesh.count }, (_, index) => {
        mesh.getMatrixAt(index, matrix);
        return place.setFromMatrixPosition(matrix).clone();
      }),
    )
    .filter((at) => Math.hypot(at.x - x, at.z - z) < 0.01).length;
}

describe('office scene', () => {
  it('office_draws_without_shader_errors', async () => {
    workshop = new Workshop();
    const office = open(workshop);
    await office.load();
    const figure = figureOf('backend', 17, 8);
    office.people([figure]);
    await office.arrived();
    show(office, companyWith(figure));
    expect(errors).toEqual([]);
    expect(bodies(office)).toHaveLength(1);
  });

  it('picture_is_not_empty', async () => {
    const office = open();
    await office.load();
    show(office, companyWith());
    expect(greys(office)).toBeGreaterThan(20);
  });

  it('missing_furniture_does_not_stop_the_office', async () => {
    const office = open(workshopOf({}));
    await office.load();
    show(office, companyWith());
    expect(errors).toEqual([]);
    expect(greys(office)).toBeGreaterThan(10);
  });

  it('lamp_goes_on_when_somebody_works', async () => {
    const office = open();
    await office.load();
    show(office, companyWith());
    const dark = lampLight(office);
    const working = { ...companyWith(), active: new Set(['backend']) };
    for (let frame = 0; frame < 6; frame += 1) office.step(frameOf(working));
    const rising = lampLight(office);
    for (let frame = 0; frame < 200; frame += 1) office.step(frameOf(working));
    expect(rising).toBeGreaterThan(dark);
    expect(lampLight(office)).toBeGreaterThan(rising + 30);
  });

  it('chair_follows_the_simulation', async () => {
    const office = open();
    await office.load();
    const chair = { id: 'backend', x: 3, z: 4, yaw: 1 };
    show(office, { ...companyWith(), chairs: [chair] });
    const shown = named(office, 'chair:backend');
    expect([shown.position.x, shown.position.z, shown.rotation.y]).toEqual([3, 4, 1]);
    expect(chairsNear(office, 3, 4)).toBe(1);
  });

  it('chairs_of_one_kind_are_drawn_in_one_go', async () => {
    const office = open();
    await office.load();
    const chairs = pieces.filter((piece) => piece.kind === 'chair');
    const tones = new Set(chairs.map((piece) => (piece.kind === 'chair' ? piece.tone : 0)));
    const meshes = chairMeshes(office);
    expect(meshes.length).toBeLessThanOrEqual(tones.size);
    expect(meshes.reduce((sum, mesh) => sum + mesh.count, 0)).toBe(chairs.length);
  });

  it('a_moving_chair_rewrites_no_furniture', async () => {
    const office = open();
    await office.load();
    const corners = () =>
      chairMeshes(office).map((mesh) => mesh.geometry.getAttribute('position') as BufferAttribute);
    expect(corners().length).toBeGreaterThan(0);
    const before = corners().map((attribute) => attribute.version);
    show(office, { ...companyWith(), chairs: [{ id: 'backend', x: 3, z: 4, yaw: 1 }] });
    expect(corners().map((attribute) => attribute.version)).toEqual(before);
  });

  it('new_person_appears_without_a_new_office', async () => {
    const office = open();
    await office.load();
    const first = figureOf('backend', 17, 8);
    office.people([first]);
    await office.arrived();
    const floor = named(office, 'floor');
    const before = bodies(office);
    const second = figureOf('frontend', 18, 8);
    office.people([first, second]);
    await office.arrived();
    expect(named(office, 'floor')).toBe(floor);
    expect(bodies(office)).toHaveLength(2);
    expect(bodies(office)).toContain(before[0]);

    office.people([{ ...first, look: { ...first.look, hair: 'long' } }, second]);
    expect(bodies(office)).toContain(before[0]);
    await office.arrived();
    expect(bodies(office)).toHaveLength(2);
    expect(bodies(office)).not.toContain(before[0]);

    expect(office.figures).toHaveLength(2);
    expect(office.figureMesh('frontend')!.object.parent).not.toBeNull();

    office.people([second]);
    expect(office.figureMesh('backend')).toBeNull();
    expect(bodies(office)).toHaveLength(1);
  });

  it('board_is_drawn_only_when_it_changes', async () => {
    const office = open();
    await office.load();
    const version = (name: string) =>
      (named<Mesh>(office, name).material as MeshBasicMaterial).map!.version;
    const plan = { title: 'acme/shop', steps: 8, done: 3 };
    office.boards(plan, numbers);
    const drawn = [version('planBoard'), version('numberBoard')];
    office.boards({ ...plan }, { ...numbers });
    expect([version('planBoard'), version('numberBoard')]).toEqual(drawn);
    office.boards(plan, { ...numbers, working: 4 });
    expect([version('planBoard'), version('numberBoard')]).toEqual([drawn[0], drawn[1]! + 1]);
    office.boards({ ...plan, done: 4 }, { ...numbers, working: 4 });
    expect(version('planBoard')).toBe(drawn[0]! + 1);
  });

  it('desk_and_person_have_a_box', async () => {
    const office = open();
    await office.load();
    const figure = figureOf('backend', 17, 8);
    office.people([figure]);
    expect(office.place({ kind: 'person', id: 'backend' })).toBeNull();
    await office.arrived();
    show(office, companyWith(figure));
    const person = office.place({ kind: 'person', id: 'backend' })!;
    expect(person.min.y).toBe(0);
    expect(person.max.y).toBeGreaterThan(1.6);
    const table = office.place({ kind: 'desk', id: 'backend' })!;
    expect((table.min.x + table.max.x) / 2).toBeCloseTo(desk.x);
    expect(office.place({ kind: 'desk', id: 'nobody' })).toBeNull();
  });

  it('solid_view_takes_glass_cones_and_edges_away', async () => {
    const office = open();
    const view = solidView(office);
    await view.ready;
    const { glass, cone, line } = office.materials;
    const full = glass.opacity;
    view.share(0.5);
    expect(glass.opacity).toBeCloseTo(full / 2);
    view.share(0);
    expect([glass.visible, cone.visible, line.visible]).toEqual([false, false, false]);
    view.share(1);
    expect([glass.visible, cone.visible, line.visible, glass.opacity]).toEqual([
      true,
      true,
      true,
      full,
    ]);
  });

  it('a_message_ends_at_the_head_the_body_has', async () => {
    const office = open();
    // sits by its numbers while the body still stands: only the body knows where the head is
    const figures = [figureOf('backend', 17, 8), figureOf('frontend', 19, 8, { seated: 1 })];
    await office.load();
    office.people(figures);
    await office.arrived();
    office.send('backend', 'frontend');
    show(office, companyWith(...figures), 1 / 60);
    let y = 0;
    office.three.traverse((one) => {
      const b = (one as Mesh).geometry?.getAttribute('b');
      if (b) y = b.getY(0);
    });
    const mesh = office.figureMesh('frontend')!;
    mesh.object.updateMatrixWorld(true);
    const bone = mesh.bones.find((joint) => joint.name === 'head')!.matrixWorld.elements[13]!;
    expect(y).toBeGreaterThan(bone + 0.1);
    expect(y).toBeLessThan(bone + 0.25);
  });

  it('first_draw_does_not_block', async () => {
    let longest = 0;
    const watch = new PerformanceObserver((list) => {
      for (const task of list.getEntries()) longest = Math.max(longest, task.duration);
    });
    workshop = new Workshop();
    const office = open(workshop);
    watch.observe({ type: 'longtask' });
    await office.load();
    show(office, companyWith());
    await frames(3);
    watch.disconnect();
    console.info(`longest block while loading: ${Math.round(longest)} ms`);
    expect(longest).toBeLessThan(400);
  });

  it('lost_context_comes_back', async () => {
    const office = open();
    await office.load();
    const figure = figureOf('backend', 17, 8);
    office.people([figure]);
    await office.arrived();
    const canvas = office.renderer.domElement;
    const event = (name: string) =>
      new Promise((done) => canvas.addEventListener(name, done, { once: true }));
    let failed = false;
    void office.failed.then(() => (failed = true));

    const extension = office.renderer.getContext().getExtension('WEBGL_lose_context')!;
    const lose = async () => {
      const lost = event('webglcontextlost');
      extension.loseContext();
      await lost;
      const restored = event('webglcontextrestored');
      await frames(1);
      extension.restoreContext();
      await restored;
    };
    await lose();
    await office.load();
    await office.arrived();
    show(office, companyWith(figure));
    expect(errors).toEqual([]);
    expect(greys(office)).toBeGreaterThan(20);
    expect(bodies(office)).toHaveLength(1);
    expect(failed).toBe(false);

    await lose();
    await frames(2);
    expect(failed).toBe(true);
  });

  it('points_that_arrive_during_a_rebuild_wait_for_it', async () => {
    let answer!: (dots: object) => void;
    const dots = new Promise((done) => (answer = done));
    const office = open({ ...workshopOf(testBuilders), dots: () => dots } as unknown as Workshop);
    await office.load();
    let arrived = false;
    void office.loadDots().then(() => (arrived = true));
    await frames(1);
    const context = office.renderer.getContext().getExtension('WEBGL_lose_context')!;
    const lost = new Promise((done) =>
      office.renderer.domElement.addEventListener('webglcontextlost', done, { once: true }),
    );
    context.loseContext();
    await lost;
    answer({});
    await frames(2);
    expect(arrived).toBe(false);
    context.restoreContext();
    await expect.poll(() => arrived, { timeout: 20_000 }).toBe(true);
  });

  it('destroy_frees_everything', async () => {
    const office = open();
    await office.load();
    const figure = figureOf('backend', 17, 8);
    office.people([figure]);
    await office.arrived();
    office.boards(null, numbers);
    show(office, companyWith(figure));
    const { renderer } = office;
    const { info } = renderer;
    expect(info.memory.textures).toBeGreaterThan(3);
    // disposing the renderer empties its counters, so they are read just before
    let left: number[] = [];
    const dispose = renderer.dispose.bind(renderer);
    renderer.dispose = () => {
      left = [info.memory.geometries, info.programs!.length, info.memory.textures];
      dispose();
    };
    office.destroy();
    office.destroy();
    expect(left.slice(0, 2)).toEqual([0, 0]);
    // three keeps one lookup table of its own
    expect(left[2]).toBeLessThanOrEqual(1);
  });
});

const working = () => ({ ...companyWith(), active: new Set(['backend']) });
const most = (attribute: BufferAttribute | InterleavedBufferAttribute) =>
  Math.max(...(attribute.array as Float32Array));

function meshWith(office: OfficeScene, name: string): Mesh {
  let found: Mesh | null = null;
  office.three.traverse((one) => {
    if ((one as Mesh).geometry?.getAttribute(name)) found = one as Mesh;
  });
  return found!;
}

function shaped(office: OfficeScene, type: string): Mesh[] {
  const found: Mesh[] = [];
  office.three.traverse((one) => {
    if ((one as Mesh).geometry?.type === type) found.push(one as Mesh);
  });
  return found;
}

async function lose(office: OfficeScene): Promise<void> {
  const canvas = office.renderer.domElement;
  const event = (name: string) =>
    new Promise((done) => canvas.addEventListener(name, done, { once: true }));
  const extension = office.renderer.getContext().getExtension('WEBGL_lose_context')!;
  const lost = event('webglcontextlost');
  extension.loseContext();
  await lost;
  const restored = event('webglcontextrestored');
  await frames(1);
  extension.restoreContext();
  await restored;
}

// a workshop whose office is answered by hand
function held(): { workshop: Workshop; fail: (reason: string) => void } {
  let fail!: (reason: string) => void;
  const office = new Promise<never>((_, no) => (fail = (reason) => no(new Error(reason))));
  const made = workshopOf(testBuilders);
  return { workshop: { ...made, office: () => office } as unknown as Workshop, fail };
}

describe('office scene guards', () => {
  it('lamps_repaint_only_every_third_frame', async () => {
    const office = open();
    await office.load();
    office.step(frameOf(companyWith()));
    const before = office.shared.lightMap.value!.version;
    for (let frame = 0; frame < 24; frame += 1) office.step(frameOf(working()));
    const painted = office.shared.lightMap.value!.version - before;
    expect(painted).toBeGreaterThan(2);
    expect(painted).toBeLessThanOrEqual(9);
  });

  it('cones_and_screens_follow_the_desk', async () => {
    const office = open();
    await office.load();
    const cones = () => meshWith(office, 'on').geometry.getAttribute('on');
    const screens = () => office.screens!.front.geometry.getAttribute('power');
    office.step(frameOf(companyWith()));
    expect([most(cones()), most(screens())]).toEqual([0, 0]);
    for (let frame = 0; frame < 200; frame += 1) office.step(frameOf(working()));
    expect([most(cones()), most(screens())]).toEqual([1, 1]);
  });

  it('without_motion_a_lamp_is_on_at_once', async () => {
    const office = open();
    await office.load();
    office.step(frameOf(companyWith()));
    const dark = lampLight(office);
    office.step(frameOf(working(), { motion: false }));
    expect(lampLight(office)).toBeGreaterThan(dark + 100);
  });

  it('bag_swings_and_ball_flies', async () => {
    const office = open();
    await office.load();
    const spot = (pose: string) => ({ spot: { pose } as Figure['spot'] });
    const players = companyWith(
      figureOf('a', 23, 24, spot('box')),
      figureOf('b', 18, 27, spot('pingPong')),
      figureOf('c', 22, 27, spot('pingPong')),
    );
    let swung = 0;
    for (let frame = 0; frame < 60; frame += 1) {
      office.step(frameOf(players, { time: frame / 60 }));
      swung = Math.max(swung, Math.abs(named(office, 'bag:bag').rotation.x));
    }
    expect(swung).toBeGreaterThan(0.01);
    expect(shaped(office, 'SphereGeometry').map((ball) => ball.visible)).toEqual([true]);
  });

  it('people_stand_on_soft_spots', async () => {
    const office = open();
    await office.load();
    const figure = figureOf('backend', 17, 8);
    office.people([figure]);
    await office.arrived();
    office.step(frameOf(companyWith(figure)));
    const [spots] = shaped(office, 'CircleGeometry') as InstancedMesh[];
    expect(spots!.count).toBe(1);
  });

  it('who_has_left_gets_no_body', async () => {
    const office = open();
    await office.load();
    const compile = office.renderer.compile.bind(office.renderer);
    office.renderer.compile = (object, ...rest) => {
      let body = false;
      object.traverse((one) => (body ||= (one as SkinnedMesh).isSkinnedMesh === true));
      if (body) office.people([]);
      return compile(object, ...rest);
    };
    office.people([figureOf('backend', 17, 8)]);
    await office.arrived();
    expect(bodies(office)).toHaveLength(0);
  });

  it('the_day_reaches_the_sun', async () => {
    const office = open();
    await office.load();
    office.daylight({ moon: 1.2, tilt: 0.5, fill: 0.6, sky: 0.07, windows: 0.1 });
    const strengths: number[] = [];
    office.three.traverse((one) => {
      if ((one as DirectionalLight).isDirectionalLight)
        strengths.push((one as DirectionalLight).intensity);
    });
    expect(strengths).toEqual([1.2, 0.6]);
  });

  it('a_jump_draws_fresh_shadows', async () => {
    const office = open();
    await office.load();
    office.shadows(2);
    const calls = (seconds: number) => {
      show(office, companyWith(), seconds);
      return office.renderer.info.render.calls;
    };
    calls(0);
    office.shadows(1);
    const all = calls(1 / 60);
    office.shadows(2);
    calls(1 / 60);
    const spared = calls(1 / 60);
    expect(spared).toBeLessThan(all);
    office.shadows(2);
    calls(1 / 60);
    expect(calls(0)).toBe(all);
  });

  it('a_new_context_draws_its_shadows_at_once', async () => {
    const office = open();
    await office.load();
    office.shadows(2);
    show(office, companyWith(), 1 / 60);
    const first = office.renderer.info.render.calls;
    await lose(office);
    await office.load();
    show(office, companyWith(), 1 / 60);
    expect(office.renderer.info.render.calls).toBe(first);
  });

  it('first_picture_with_people_compiles_nothing_new', async () => {
    const office = open();
    await office.load();
    const figure = figureOf('backend', 17, 8);
    office.people([figure]);
    await office.arrived();
    const ready = office.renderer.info.programs!.length;
    show(office, companyWith(figure));
    expect(office.renderer.info.programs!.length).toBe(ready);
  });

  it('size_allocates_the_picture_once', () => {
    const office = open();
    const changes = new MutationObserver(() => {});
    changes.observe(office.renderer.domElement, { attributeFilter: ['width', 'height'] });
    office.size(320, 180, 2);
    expect(changes.takeRecords()).toHaveLength(2);
    expect(office.renderer.domElement.width).toBe(640);
  });

  it('a_loss_after_a_minute_is_no_failure', async () => {
    const office = open();
    await office.load();
    let failed = false;
    void office.failed.then(() => (failed = true));
    const real = performance.now.bind(performance);
    let later = 0;
    const clock = vi.spyOn(performance, 'now').mockImplementation(() => real() + later);
    await lose(office);
    await office.load();
    later = 61_000;
    await lose(office);
    await office.load();
    clock.mockRestore();
    expect(failed).toBe(false);
  });

  it('a_failed_office_still_lets_go', async () => {
    const office = open();
    await office.load();
    await lose(office);
    await office.load();
    await lose(office);
    await office.failed;
    const gl = office.renderer.getContext();
    expect(gl.isContextLost()).toBe(false);
    office.destroy();
    expect(gl.isContextLost()).toBe(true);
  });

  it('a_font_that_does_not_load_costs_only_letters', async () => {
    const load = document.fonts.load.bind(document.fonts);
    const broken = vi
      .spyOn(document.fonts, 'load')
      .mockImplementation((font, text) =>
        font.includes('Inter') ? Promise.reject(new Error('offline')) : load(font, text),
      );
    const office = open();
    await expect(office.load()).resolves.toBeUndefined();
    broken.mockRestore();
  });

  it('destroy_while_loading_rejects_nothing', async () => {
    const source = held();
    const office = open(source.workshop);
    let rejected = false;
    office.load().catch(() => (rejected = true));
    office.destroy();
    source.fail('the workshop is closed');
    await frames(3);
    expect(rejected).toBe(false);
  });

  it('a_reload_that_fails_is_said', async () => {
    let asked = 0;
    const made = workshopOf(testBuilders);
    const office = open({
      ...made,
      office: () => (asked++ ? Promise.reject(new Error('gone')) : made.office()),
    } as unknown as Workshop);
    await office.load();
    let failed = false;
    void office.failed.then(() => (failed = true));
    await lose(office);
    await frames(3);
    expect(failed).toBe(true);
  });
});
