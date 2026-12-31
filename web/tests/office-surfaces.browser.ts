import '@fontsource-variable/inter/wght.css';
import '@fontsource-variable/roboto-flex/wdth.css';
import '@fontsource-variable/space-grotesk/wght.css';
import {
  CanvasTexture,
  Mesh,
  OrthographicCamera,
  PlaneGeometry,
  Scene,
  SRGBColorSpace,
  WebGLRenderer,
  type BufferGeometry,
  type Material,
  type Texture,
} from 'three';
import { afterAll, beforeAll, expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { pull } from '../src/motion/spring';
import { floorSize, rooms } from '../src/office/floor/rooms';
import { randomOf } from '../src/office/random';
import type { ScreenPlace } from '../src/office/scene/kit';
import { createShared } from '../src/office/scene/shared';
import type { Brush } from '../src/office/scene/surfaces/brush';
import { drawFloor, pixelsPerMetre } from '../src/office/scene/surfaces/floor';
import { shade } from '../src/office/scene/surfaces/brush';
import { drawNumberBoard, type BoardNumbers } from '../src/office/scene/surfaces/numberBoard';
import { pictureMaterial } from '../src/office/scene/surfaces/pictureMaterial';
import { drawPlanBoard } from '../src/office/scene/surfaces/planBoard';
import { atlasTexture, screenMaterial } from '../src/office/scene/surfaces/screenMaterial';
import { ScreenMesh } from '../src/office/scene/surfaces/screenMesh';
import { drawScreens, screenKinds } from '../src/office/scene/surfaces/screens';
import { ceoId, type OfficePlan } from '../src/office/state';

const floor = { width: floorSize.width * pixelsPerMetre, height: floorSize.depth * pixelsPerMetre };
const atlas = { width: 1536, height: 1152 };
const planBoard = { width: 1440, height: 620 };
const numberBoard = { width: 1024, height: 300 };
const plan: OfficePlan = { title: 'acme/shop checkout', steps: 8, done: 3 };
const numbers: BoardNumbers = {
  working: 9,
  waiting: 2,
  archive: 1,
  pause: 4,
  doneToday: 24,
  needsYou: 1,
};

type Painter = (brush: Brush) => void;

const paintFloor: Painter = (brush) =>
  drawFloor(brush, floor.width, floor.height, randomOf('floor'));
const paintScreens: Painter = (brush) =>
  drawScreens(brush, atlas.width, atlas.height, randomOf('screens'));
const paintPlan =
  (shown: OfficePlan | null): Painter =>
  (brush) =>
    drawPlanBoard(brush, planBoard.width, planBoard.height, shown, randomOf('board'));
const paintNumbers =
  (shown: BoardNumbers): Painter =>
  (brush) =>
    drawNumberBoard(brush, numberBoard.width, numberBoard.height, shown);

function draw(paint: Painter, scale: number, width: number, height: number, margin = 0) {
  const canvas = new OffscreenCanvas(width, height);
  const brush = canvas.getContext('2d', { willReadFrequently: true })!;
  brush.translate(margin, margin);
  brush.scale(scale, scale);
  paint(brush);
  brush.setTransform(1, 0, 0, 1, 0, 0);
  return brush.getImageData(0, 0, width, height);
}

interface Written {
  text: string;
  x: number;
  y: number;
  left: number;
  right: number;
}

function written(paint: Painter): Written[] {
  const brush = new OffscreenCanvas(1, 1).getContext('2d')!;
  const list: Written[] = [];
  brush.fillText = (text, x, y, most = Infinity) => {
    const width = Math.min(brush.measureText(text).width, most);
    const left = brush.textAlign === 'center' ? x - width / 2 : x;
    list.push({ text, x, y, left, right: left + width });
  };
  paint(brush);
  return list;
}

type Spot = readonly [x: number, y: number];

function outlined(paint: Painter) {
  const brush = new OffscreenCanvas(1, 1).getContext('2d')!;
  const boxes: DOMRect[] = [];
  const strokes: Spot[][] = [];
  let path: Spot[] = [];
  let curves = 0;
  brush.beginPath = () => (path = []);
  brush.moveTo = (x, y) => path.push([x, y]);
  brush.lineTo = (x, y) => path.push([x, y]);
  brush.bezierCurveTo = () => (curves += 1);
  brush.stroke = () => strokes.push(path);
  brush.strokeRect = (x, y, width, height) => boxes.push(new DOMRect(x, y, width, height));
  paint(brush);
  return { boxes, strokes, curves };
}

// a tick is a stroke of three points that starts inside a box
function ticks(shown: OfficePlan): boolean[] {
  const { boxes, strokes } = outlined(paintPlan(shown));
  return boxes.map((box) =>
    strokes.some(
      (stroke) =>
        stroke.length === 3 &&
        stroke[0]![0] > box.left &&
        stroke[0]![0] < box.right &&
        stroke[0]![1] > box.top &&
        stroke[0]![1] < box.bottom,
    ),
  );
}

function part(picture: ImageData, left: number, top: number, width: number, height: number) {
  const values: number[] = [];
  for (let y = top; y < top + height; y += 1)
    for (let x = left; x < left + width; x += 1)
      values.push(picture.data[(y * picture.width + x) * 4]!);
  return values;
}

const mean = (values: number[]) => values.reduce((sum, value) => sum + value, 0) / values.length;
const differing = (one: ImageData, other: ImageData) =>
  one.data.reduce((count, value, index) => count + (value === other.data[index] ? 0 : 1), 0);

beforeAll(async () => {
  await Promise.all(
    ['Inter Variable', 'Roboto Flex Variable', 'Space Grotesk Variable'].map((family) =>
      document.fonts.load(`16px "${family}"`),
    ),
  );
});

test('every_room_has_a_floor', () => {
  const brush = new OffscreenCanvas(1, 1).getContext('2d')!;
  const areas: string[] = [];
  const note = (x: number, y: number, width: number, height: number) =>
    areas.push([x, y, width, height].map(Math.round).join(' '));
  brush.fillRect = note;
  brush.rect = note;

  paintFloor(brush);

  for (const room of rooms) {
    const metres = [room.left, room.back, room.right - room.left, room.front - room.back];
    const area = metres.map((value) => Math.round(value * pixelsPerMetre)).join(' ');
    expect(areas, room.id).toContain(area);
  }
});

const patch = (x: number, z: number, width = 1, depth = 1) => {
  const canvas = new OffscreenCanvas(width * pixelsPerMetre, depth * pixelsPerMetre);
  const brush = canvas.getContext('2d', { willReadFrequently: true })!;
  brush.translate(-x * pixelsPerMetre, -z * pixelsPerMetre);
  paintFloor(brush);
  return brush.getImageData(0, 0, canvas.width, canvas.height);
};

const level = (picture: ImageData, x: number, y: number) =>
  picture.data[(y * picture.width + x) * 4]!;

function changes(picture: ImageData, right: number, down: number): number {
  let count = 0;
  for (let y = 0; y < picture.height - down; y += 1)
    for (let x = 0; x < picture.width - right; x += 1)
      if (Math.abs(level(picture, x, y) - level(picture, x + right, y + down)) > 1) count += 1;
  return count / (picture.width * picture.height);
}

function kindOf(picture: ImageData): 'carpet' | 'planks' | 'tiles' {
  if (changes(picture, 1, 0) > 0.15) return 'carpet';
  return changes(picture, 0, 1) > 0.08 ? 'planks' : 'tiles';
}

test('every_room_has_its_kind_of_floor', () => {
  const places = {
    carpet: [patch(15, 1), patch(1, 10), patch(18, 10), patch(18, 14), patch(18, 19)],
    planks: [patch(0.5, 5.7), patch(8, 1), patch(23, 1), patch(26, 23)],
    tiles: [patch(29, 1), patch(1, 23)],
  };

  for (const [kind, patches] of Object.entries(places))
    expect(patches.map(kindOf), kind).toEqual(patches.map(() => kind));
});

test('bar_sign_and_lane_marks_lie_on_the_floor', () => {
  const bar = patch(12, 23);
  const sign = patch(4.65, 3.2);
  const lane = patch(0, 7.5);
  const crossing = patch(15.5, 9);

  expect(level(bar, 32, 32)).toBeGreaterThan(52);
  expect(level(bar, 16, 32)).toBeLessThan(level(bar, 32, 32) - 8);
  expect(level(sign, 40, 40)).toBeGreaterThan(150);
  expect(level(lane, 40, 36)).toBeGreaterThan(level(lane, 45, 36) + 15);
  expect(level(crossing, 36, 40)).toBeGreaterThan(level(crossing, 36, 45) + 15);
});

test('floor_is_the_same_every_time', () => {
  const one = draw(paintFloor, 0.15, 408, 360);
  const other = draw(paintFloor, 0.15, 408, 360);

  expect(differing(one, other)).toBe(0);
});

test('atlas_holds_nine_pictures', () => {
  const picture = draw(paintScreens, 0.25, 384, 288);
  const cells = Array.from({ length: 9 }, (_, index) =>
    part(picture, (index % 3) * 128, Math.floor(index / 3) * 96, 128, 96),
  );

  for (const cell of cells) expect(new Set(cell).size).toBeGreaterThan(3);
  expect(new Set(cells.map((cell) => cell.join())).size).toBe(9);
});

test('no_surface_shows_a_foreign_word', () => {
  const words = [paintFloor, paintScreens, paintPlan(plan), paintNumbers(numbers)]
    .flatMap(written)
    .map((entry) => entry.text);
  const own = ['SHOP', '96 %', 'Notizen', '09480', plan.title];
  const labels = ['Arbeiten', 'Warten', 'Archiv', 'Pause', 'Fertig heute', 'Braucht dich'];

  expect(words).toEqual(expect.arrayContaining([...labels, plan.title, 'SHOP']));
  expect(
    words.filter((word) => !/^\d+$/.test(word) && ![...own, ...labels].includes(word)),
  ).toEqual([]);
});

test('surfaces_are_grey', () => {
  const pictures = [
    draw(paintFloor, 0.15, 408, 360),
    draw(paintScreens, 0.25, 384, 288),
    draw(paintPlan(plan), 0.4, 576, 248),
    draw(paintNumbers(numbers), 0.5, 512, 150),
  ];

  for (const { data } of pictures)
    for (let index = 0; index < data.length; index += 4) {
      const [red, green, blue] = data.subarray(index, index + 3);
      expect(Math.abs(red! - green!)).toBeLessThanOrEqual(2);
      expect(Math.abs(blue! - red!)).toBeLessThanOrEqual(10);
    }
});

test('board_without_a_plan_is_empty', () => {
  const picture = draw(paintPlan(null), 0.4, 576, 248);

  expect(written(paintPlan(null))).toEqual([]);
  expect(new Set(part(picture, 0, 0, 576, 248)).size).toBe(1);
  expect(picture.data[0]).toBeGreaterThan(180);
});

test('board_ticks_what_is_done', () => {
  const ticked = (done: number) => ticks({ ...plan, steps: 5, done }).filter(Boolean).length;

  for (const done of [0, 1, 2, 3, 4, 5]) expect(ticked(done)).toBe(done);
});

test('ticks_show_the_steps_around_the_present_one', () => {
  expect(ticks({ ...plan, steps: 8, done: 0 })).toEqual([false, false, false, false, false]);
  expect(ticks({ ...plan, steps: 8, done: 5 })).toEqual([true, true, false, false, false]);
  expect(ticks({ ...plan, steps: 8, done: 8 })).toEqual([true, true, true, true, true]);
  expect(ticks({ ...plan, steps: 16, done: 15 })).toEqual([true, true, true, true, false]);
  expect(ticks({ ...plan, steps: 3, done: 1 })).toEqual([true, false, false]);
});

test('done_notes_are_darker', () => {
  const notes = (done: number) =>
    mean(part(draw(paintPlan({ ...plan, done }), 0.4, 576, 248), 384, 24, 180, 200));

  expect(notes(3)).toBeLessThan(notes(0));
  expect(notes(6)).toBeLessThan(notes(3));
});

test('board_uses_its_whole_face', () => {
  for (const steps of [3, 8, 15]) {
    const picture = draw(paintPlan({ ...plan, steps, done: 1 }), 0.4, 576, 248);
    const marked = (left: number, top: number, width: number, height: number) =>
      new Set(part(picture, left, top, width, height)).size > 1;

    expect(marked(20, 64, 160, 60), `ticks ${steps}`).toBe(true);
    expect(marked(224, 72, 128, 140), `curve ${steps}`).toBe(true);
    expect(marked(392, 165, 80, 50), `notes ${steps}`).toBe(true);
  }
});

test('curve_grows_only_with_a_plan', () => {
  expect(outlined(paintPlan(plan)).curves).toBe(1);
  expect(outlined(paintPlan(null)).curves).toBe(0);
});

test('long_title_stays_on_the_board', () => {
  const title = 'acme/shop checkout '.repeat(12);
  const [shown, ...rest] = written(paintPlan({ ...plan, title }));

  expect(rest).toEqual([]);
  expect(shown!.text.endsWith('...')).toBe(true);
  expect(title.startsWith(shown!.text.slice(0, -3))).toBe(true);
  expect(shown!.right).toBeLessThanOrEqual(planBoard.width - 40);
});

test('very_long_title_is_cut_without_measuring_it_all', () => {
  const measured: number[] = [];
  const brush = new OffscreenCanvas(1, 1).getContext('2d')!;
  const measure = brush.measureText.bind(brush);
  brush.measureText = (text) => (measured.push(text.length), measure(text));

  paintPlan({ ...plan, title: 'm'.repeat(20000) })(brush);

  expect(measured.length).toBeLessThanOrEqual(110);
  expect(Math.max(...measured)).toBeLessThanOrEqual(210);
});

test('cut_title_holds_whole_letters_and_no_space_before_the_dots', () => {
  const titleOf = (title: string) => written(paintPlan({ ...plan, title }))[0]!.text;
  const rockets = titleOf(`acme/shop ${'\u{1F680}'.repeat(80)}`);

  expect(rockets).not.toMatch(/\p{Surrogate}/u);
  for (let start = 10; start < 60; start += 1)
    expect(titleOf(`${'a'.repeat(start)} ${'b'.repeat(80)}`)).not.toMatch(/\s\.\.\.$/);
});

test('sixteen_steps_do_not_leave_the_board', () => {
  const margin = 20;
  const onStage = (steps: number) =>
    draw(paintPlan({ ...plan, steps, done: steps }), 0.4, 616, 288, margin);
  const sixteen = onStage(16);
  const inside = (x: number, y: number) =>
    x >= margin && x < margin + 576 && y >= margin && y < margin + 248;

  for (let y = 0; y < sixteen.height; y += 1)
    for (let x = 0; x < sixteen.width; x += 1)
      if (!inside(x, y)) expect(sixteen.data[(y * sixteen.width + x) * 4 + 3]).toBe(0);
  expect(differing(sixteen, onStage(15))).toBe(0);
  expect(differing(sixteen, onStage(14))).toBeGreaterThan(0);
});

test('every_number_stands_by_its_own_label', () => {
  const words = written(paintNumbers({ ...numbers, needsYou: 3 }));
  const beside = (label: string) => {
    const name = words.find((word) => word.text === label)!;
    return words
      .filter((word) => /^\d$/.test(word.text) && Math.abs(word.y - name.y) < 10)
      .filter((word) => word.x < name.x && word.x > name.x - 128)
      .map((word) => word.text)
      .join('');
  };
  const labels = ['Arbeiten', 'Warten', 'Archiv', 'Pause', 'Fertig heute', 'Braucht dich'];

  expect(labels.map(beside)).toEqual(['9', '2', '1', '4', '24', '3']);
});

test('big_number_ends_before_its_label', () => {
  const words = written(paintNumbers({ ...numbers, working: 1240 }));
  const label = words.find((word) => word.text === 'Arbeiten')!;
  const digits = words.filter((word) => word.y === label.y + 4 && word.x < label.x);

  expect(digits.map((digit) => digit.text).join('')).toBe('1240');
  expect(Math.max(...digits.map((digit) => digit.right))).toBeLessThanOrEqual(label.x);
});

test('changed_number_leaves_the_others_in_place', () => {
  const nine = draw(paintNumbers(numbers), 0.5, 512, 150);
  const ten = draw(paintNumbers({ ...numbers, working: 10 }), 0.5, 512, 150);

  expect(differing(nine, ten)).toBeGreaterThan(0);
  expect(part(ten, 165, 0, 347, 150)).toEqual(part(nine, 165, 0, 347, 150));
  expect(part(ten, 0, 75, 165, 75)).toEqual(part(nine, 0, 75, 165, 75));
});

const screenPlace = (
  owner: string | null,
  x: number,
  other: Partial<ScreenPlace> = {},
): ScreenPlace => ({
  kind: 'document',
  x,
  y: 0,
  z: 0,
  yaw: 0,
  pitch: 0,
  width: 1,
  height: 1,
  owner,
  ...other,
});

const power = (geometry: BufferGeometry) =>
  Array.from(geometry.getAttribute('power').array as Float32Array);

const size = 64;
let renderer: WebGLRenderer;
const used: (Material | Texture | BufferGeometry)[] = [];
const kept = <T extends Material | Texture | BufferGeometry>(thing: T): T => (
  used.push(thing),
  thing
);

beforeAll(() => {
  renderer = new WebGLRenderer();
  renderer.setSize(size, size, false);
});

afterAll(() => {
  for (const thing of used) thing.dispose();
  renderer.dispose();
});

// red channel row by row from the top, as seen from the front or from behind
function seen(scene: Scene, side: 'front' | 'behind' = 'front'): number[][] {
  const camera = new OrthographicCamera(-0.5, 0.5, 0.5, -0.5, 0.1, 10);
  camera.position.z = side === 'front' ? 2 : -2;
  camera.lookAt(0, 0, 0);
  renderer.render(scene, camera);
  const gl = renderer.getContext();
  const pixels = new Uint8Array(size * size * 4);
  gl.readPixels(0, 0, size, size, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  return Array.from({ length: size }, (_, row) =>
    Array.from({ length: size }, (_, column) => pixels[((size - 1 - row) * size + column) * 4]!),
  );
}

const all = (picture: number[][]) => picture.flat();
const halves = (picture: number[][]) =>
  [0, size / 2].map((from) =>
    mean(picture.flatMap((row) => row.slice(from + 4, from + size / 2 - 4))),
  );

function flatCanvas(width: number, height: number, levels: readonly (readonly string[])[]) {
  const canvas = new OffscreenCanvas(width, height);
  const brush = canvas.getContext('2d')!;
  const rows = levels.length;
  for (const [row, columns] of levels.entries())
    for (const [column, style] of columns.entries()) {
      brush.fillStyle = style;
      brush.fillRect(
        (column * width) / columns.length,
        (row * height) / rows,
        width / columns.length,
        height / rows,
      );
    }
  return canvas;
}

const atlasLevel = (index: number) => 20 + index * 22;
const flatAtlas = () =>
  flatCanvas(
    96,
    96,
    [0, 1, 2].map((row) => [0, 1, 2].map((column) => shade(atlasLevel(row * 3 + column), 0))),
  );
const splitAtlas = () =>
  flatCanvas(
    96,
    96,
    Array(3).fill(
      Array(3)
        .fill([shade(220), shade(40)])
        .flat(),
    ),
  );

function screenScene(canvas: OffscreenCanvas, places: readonly ScreenPlace[]) {
  const shared = createShared();
  const atlas = kept(atlasTexture(canvas));
  const screens = new ScreenMesh(places, kept(screenMaterial(atlas, shared)));
  kept(screens.front.geometry);
  kept(screens.back.geometry);
  return { shared, screens, scene: new Scene().add(screens.front) };
}

function drawnAtlas() {
  const canvas = new OffscreenCanvas(384, 288);
  drawScreens(canvas.getContext('2d')!, canvas.width, canvas.height, randomOf('screens'));
  return canvas;
}

test('every_kind_shows_its_own_cell_of_the_atlas', () => {
  for (const [index, kind] of screenKinds.entries()) {
    const { scene } = screenScene(flatAtlas(), [screenPlace(null, 0, { kind })]);
    const near = atlasLevel(index) * 1.12 + 0.045 * 255;

    expect(Math.abs(seen(scene)[3]![size / 2]! - near), kind).toBeLessThan(4);
  }
});

test('dotted_screens_are_rings_with_dark_between_them', () => {
  const { shared, scene } = screenScene(flatCanvas(96, 96, [[shade(200)]]), [screenPlace(null, 0)]);
  const solid = all(seen(scene));
  shared.dots.value = 1;
  const dotted = all(seen(scene));

  expect(Math.max(...solid) - Math.min(...solid)).toBeLessThan(3);
  expect(Math.min(...dotted)).toBeLessThan(30);
  expect(Math.max(...dotted)).toBeGreaterThan(200);
});

test('dimmed_rooms_have_darker_screens', () => {
  const { shared, scene } = screenScene(flatCanvas(96, 96, [[shade(200)]]), [screenPlace(null, 0)]);
  shared.dots.value = 1;
  const bright = mean(all(seen(scene)));
  shared.dim.value = 1;
  shared.room.value.set(10, 10, 11, 11);

  expect(mean(all(seen(scene)))).toBeLessThan(bright * 0.6);
});

test('code_moves_with_the_time', () => {
  const { shared, scene } = screenScene(drawnAtlas(), [screenPlace(null, 0, { kind: 'editor' })]);
  const first = all(seen(scene));
  shared.time.value = 30;

  expect(all(seen(scene))).not.toEqual(first);
});

test('back_face_reads_like_the_front', () => {
  const { shared, screens, scene } = screenScene(splitAtlas(), [screenPlace('backend', 0)]);
  screens.set('backend', true);
  screens.step(10);
  shared.dots.value = 1;
  const [left, right] = halves(seen(scene));

  expect(screens.back.visible).toBe(false);
  screens.back.visible = true;
  scene.add(screens.back);
  const [backLeft, backRight] = halves(seen(scene, 'behind'));

  expect(left!).toBeGreaterThan(right! + 20);
  expect(backLeft!).toBeGreaterThan(backRight! + 20);
});

test('only_people_have_a_back_face', () => {
  const places = [
    screenPlace('backend', 0),
    screenPlace(ceoId, 2),
    screenPlace(null, 4),
    screenPlace('freelance-1', 6),
  ];
  const { screens } = screenScene(flatAtlas(), places);
  const back = screens.back.geometry.getAttribute('position');

  expect(screens.front.geometry.getAttribute('position').count).toBe(16);
  expect(back.count).toBe(4);
  expect(back.getX(0)).toBeCloseTo(-0.5);
});

test('turned_screen_turns_its_corners', () => {
  const extent = (geometry: BufferGeometry, axis: 'x' | 'y' | 'z') => {
    geometry.computeBoundingBox();
    const { min, max } = geometry.boundingBox!;
    return [min[axis], max[axis]];
  };
  const { screens } = screenScene(flatAtlas(), [
    screenPlace('backend', 3, { yaw: Math.PI / 2, pitch: -0.5, height: 2 }),
  ]);
  const [low, high] = extent(screens.front.geometry, 'x');

  expect(high! - 3).toBeCloseTo(Math.sin(0.5));
  expect(3 - low!).toBeCloseTo(Math.sin(0.5));
  expect(extent(screens.front.geometry, 'z')[1]).toBeCloseTo(0.5);
  expect(extent(screens.back.geometry, 'x')[0]).toBeCloseTo(low! - 0.05 * Math.cos(0.5));
});

test('screen_goes_dark_softly', () => {
  const { screens, scene } = screenScene(drawnAtlas(), [
    screenPlace('backend', 0),
    screenPlace(null, 2),
    screenPlace('frontend', 4),
  ]);
  const owned = () => power(screens.front.geometry).slice(0, 4);

  screens.set('backend', true);
  screens.step(10);
  const lit = mean(all(seen(scene)));
  expect(owned()).toEqual([1, 1, 1, 1]);

  screens.front.geometry.getAttribute('power').setX(8, 0.5);
  screens.set('backend', false);
  expect(owned()).toEqual([1, 1, 1, 1]);
  screens.step(0.1);
  const fading = { value: 1, speed: 0 };
  pull(fading, 0, pace.lightRate, 0.1);
  expect(owned()[0]).toBeCloseTo(fading.value, 5);
  expect(power(screens.back.geometry)[0]).toBe(owned()[0]);
  expect(power(screens.front.geometry)[8]).toBe(0.5);
  screens.step(10);

  expect(owned()).toEqual([0, 0, 0, 0]);
  expect(power(screens.front.geometry).slice(4, 8)).toEqual([1, 1, 1, 1]);
  expect(mean(all(seen(scene)))).toBeLessThan(lit / 4);
});

test('disposed_screens_leave_no_geometry_behind', () => {
  const { screens, scene } = screenScene(flatAtlas(), [screenPlace('backend', 0)]);
  const before = renderer.info.memory.geometries;
  screens.back.visible = true;
  scene.add(screens.back);
  seen(scene);
  expect(renderer.info.memory.geometries).toBe(before + 2);
  screens.dispose();

  expect(renderer.info.memory.geometries).toBe(before);
});

function boardScene(light: boolean) {
  const shared = createShared();
  const map = kept(new CanvasTexture(flatCanvas(360, 155, [[shade(201), shade(43)]])));
  map.colorSpace = SRGBColorSpace;
  const material = kept(pictureMaterial(shared, { map, width: 1, height: 1, light }));
  const scene = new Scene().add(new Mesh(kept(new PlaneGeometry(1, 1)), material));
  return { shared, scene };
}

test('light_board_turns_around_behind_the_dots', () => {
  const { shared, scene } = boardScene(true);
  const [paper, ink] = halves(seen(scene));
  shared.dots.value = 1;
  const picture = seen(scene);
  const [dotPaper, dotInk] = halves(picture);

  expect(paper!).toBeGreaterThan(ink! + 80);
  expect(dotInk!).toBeGreaterThan(dotPaper! + 40);
  expect(dotPaper!).toBeLessThan(30);
});

test('dark_board_keeps_its_light_parts_as_dots', () => {
  const { shared, scene } = boardScene(false);
  shared.dots.value = 1;
  const picture = seen(scene);
  const [paper, ink] = halves(picture);

  expect(paper!).toBeGreaterThan(ink! + 40);
  expect(Math.min(...all(picture))).toBeLessThan(40);
});
