import { afterEach, describe, expect, test, vi } from 'vitest';
import { cdp } from 'vitest/browser';
import { OfficeInput } from '../src/office/camera/input';
import { OfficeKeys } from '../src/office/camera/keys';
import { passThrough } from '../src/office/labels/passThrough';
import type { Place, Target } from '../src/office/office';
import { cameraAt, companyOf, figureAt, run } from './support/officeCamera';

let cleanup: (() => void)[] = [];
afterEach(() => {
  cleanup.splice(0).forEach((step) => step());
  document.body.replaceChildren();
});

// whose desk is not the one of their own name
const desks: Record<string, string> = {};

function office(...figures: ReturnType<typeof figureAt>[]) {
  const canvas = document.createElement('canvas');
  canvas.width = 640;
  canvas.height = 360;
  canvas.style.cssText = 'position: fixed; left: 0; top: 0; width: 640px; height: 360px';
  document.body.append(canvas);
  // a made up event has no pointer to capture, the real mouse below keeps its own
  const capture = canvas.setPointerCapture.bind(canvas);
  canvas.setPointerCapture = (id) => {
    if (id !== real) return;
    capture(id);
  };

  const company = companyOf(...figures);
  const sim = {
    ...company,
    walkTo: vi.fn(),
    steer: vi.fn(),
    greet: vi.fn(() => 'mira'),
    deskOf: (person: string) => desks[person] ?? person,
  };
  const camera = cameraAt(company, 640, 360);
  const tell = {
    picked: vi.fn<(target: Target) => void>(),
    moved: vi.fn<(place: Place) => void>(),
    hovered: vi.fn<(target: Target | null) => void>(),
    switchView: vi.fn(),
  };
  const input = new OfficeInput(canvas, camera, sim, tell);
  const keys = new OfficeKeys(camera, sim, tell);
  cleanup.push(() => input.destroy());

  const send = (
    type: string,
    x: number,
    y: number,
    over: PointerEventInit = {},
    on: EventTarget = canvas,
  ) =>
    on.dispatchEvent(
      new PointerEvent(type, {
        pointerId: 1,
        pointerType: 'mouse',
        button: 0,
        buttons: type === 'pointerup' ? 0 : 1,
        clientX: x,
        clientY: y,
        bubbles: true,
        cancelable: true,
        ...over,
      }),
    );
  const wheel = (x: number, y: number, deltaY: number) =>
    canvas.dispatchEvent(
      new WheelEvent('wheel', { clientX: x, clientY: y, deltaY, cancelable: true }),
    );
  const settle = (seconds = 1.5) => run(camera, seconds, company);
  const screenOf = (x: number, y: number, z: number) => camera.project({ x, y, z });
  const onScreen = (point: { x: number; z: number }) => screenOf(point.x, 0, point.z);

  return { canvas, camera, sim, tell, input, keys, send, wheel, settle, screenOf, onScreen };
}

// the pointer id of the mouse of the browser
const real = 1;

function mouse(type: 'mousePressed' | 'mouseMoved' | 'mouseReleased', x: number, y: number) {
  return cdp().send('Input.dispatchMouseEvent', {
    type,
    x,
    y,
    button: 'left',
    buttons: type === 'mouseReleased' ? 0 : 1,
    clickCount: 1,
  });
}

test('small_move_is_a_click', () => {
  const { send, tell, settle, camera } = office(figureAt('kai', 17, 15));
  const at = camera.project({ x: 17, y: 1.1, z: 15 });
  send('pointerdown', at.x, at.y);
  send('pointermove', at.x + 3, at.y + 4);
  settle();
  send('pointerup', at.x + 3, at.y + 4);
  expect(tell.picked).toHaveBeenCalledWith({ kind: 'person', id: 'kai' });

  tell.picked.mockClear();
  send('pointerdown', at.x, at.y);
  send('pointermove', at.x + 9, at.y);
  send('pointerup', at.x + 9, at.y);
  expect(tell.picked).not.toHaveBeenCalled();
});

test('the_dragged_floor_stays_under_the_pointer', () => {
  const { send, camera, settle, onScreen } = office();
  const point = camera.floorAt(300, 200)!;
  send('pointerdown', 300, 200);
  for (let step = 1; step <= 10; step += 1) {
    send('pointermove', 300 + step * 9, 200 - step * 5);
    settle(1 / 60);
  }
  expect(onScreen(point).x).toBeCloseTo(390, 3);
  expect(onScreen(point).y).toBeCloseTo(150, 3);
});

test.for([
  ['right button', { button: 2, buttons: 2 }],
  ['shift', { shiftKey: true }],
])('turning with the %s', ([, over]) => {
  const { send, camera, settle } = office();
  const before = camera.lens.azimuth;
  send('pointerdown', 300, 200, over as PointerEventInit);
  send('pointermove', 400, 200, over as PointerEventInit);
  settle(1 / 60);
  expect(camera.lens.azimuth).toBeCloseTo(before - 0.6, 6);
});

test('person_turns_instead_of_dragging', () => {
  const { send, camera, settle } = office(figureAt('kai', 10, 12));
  camera.go({ level: 'person', person: 'kai' });
  settle(3);
  const before = camera.lens.azimuth;
  send('pointerdown', 300, 200);
  send('pointermove', 350, 200);
  settle(1 / 60);
  expect(camera.lens.azimuth).toBeCloseTo(before - 0.3, 6);
  expect(camera.lens.x).toBeCloseTo(10, 3);
});

test('pinch_zooms_to_its_middle', () => {
  const { send, camera, settle, onScreen } = office();
  const point = camera.floorAt(320, 180)!;
  const size = camera.lens.distance;
  const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
  send('pointerdown', 270, 180, finger(1));
  send('pointerdown', 370, 180, finger(2));
  for (let step = 1; step <= 10; step += 1) {
    send('pointermove', 270 - step * 5, 180, finger(1));
    send('pointermove', 370 + step * 5, 180, finger(2));
    settle(1 / 60);
  }
  expect(camera.lens.distance / size).toBeCloseTo(0.5, 3);
  expect(onScreen(point).x).toBeCloseTo(320, 2);
  expect(onScreen(point).y).toBeCloseTo(180, 2);
});

test('two_fingers_turn_and_move_together', () => {
  const { send, camera, settle, onScreen } = office();
  const point = camera.floorAt(320, 180)!;
  const before = camera.lens.azimuth;
  const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
  send('pointerdown', 270, 180, finger(1));
  send('pointerdown', 370, 180, finger(2));
  send('pointermove', 320, 150, finger(1));
  send('pointermove', 320, 250, finger(2));
  settle(1 / 60);
  expect(camera.lens.azimuth).toBeCloseTo(before + Math.PI / 2, 6);
  expect(onScreen(point).x).toBeCloseTo(320, 2);
  expect(onScreen(point).y).toBeCloseTo(200, 2);
});

describe('drag_ends_when_the_pointer_is_lost', () => {
  test.for(['pointercancel', 'lostpointercapture', 'blur', 'release outside'])('%s', (way) => {
    const { send, camera, settle, canvas } = office();
    send('pointerdown', 300, 200);
    send('pointermove', 340, 200);
    settle(1 / 60);
    if (way === 'blur') window.dispatchEvent(new Event('blur'));
    else if (way === 'release outside') send('pointermove', 500, 200, { buttons: 0 }, canvas);
    else send(way, 340, 200);
    settle(3);
    const rest = camera.lens.x;
    send('pointermove', 500, 260);
    settle(1);
    expect(camera.lens.x).toBeCloseTo(rest, 3);
  });
});

describe('a_drag_goes_on_outside_the_window', () => {
  test.for(['pointerup', 'lostpointercapture', 'blur'])('until %s', async (way) => {
    const { camera, settle, canvas } = office();
    await mouse('mousePressed', 300, 200);
    await mouse('mouseMoved', 340, 200);
    settle(1 / 60);
    const point = camera.floorAt(340, 200)!;
    await mouse('mouseMoved', -200, 150);
    settle(1 / 60);
    expect(camera.project({ x: point.x, y: 0, z: point.z }).x).toBeLessThan(100);

    if (way === 'blur') window.dispatchEvent(new Event('blur'));
    else if (way === 'lostpointercapture') canvas.releasePointerCapture(real);
    else await mouse('mouseReleased', -200, 150);
    await new Promise(requestAnimationFrame);
    settle(3);
    const rest = camera.lens.x;
    await mouse('mouseMoved', 400, 260);
    await new Promise(requestAnimationFrame);
    settle(1);
    expect(camera.lens.x).toBeCloseTo(rest, 3);
    await mouse('mouseReleased', 400, 260);
  });
});

test('the_pointer_is_known_while_dragging', () => {
  const { send, input } = office();
  send('pointerdown', 300, 200);
  send('pointermove', 340, 210);
  expect(input.pointer).toEqual({ x: 340, y: 210 });
});

test('the_wheel_zooms_to_the_pointer', () => {
  const { camera, wheel, settle, onScreen } = office();
  const point = camera.floorAt(400, 220)!;
  const size = camera.lens.distance;
  wheel(400, 220, -200);
  settle(3);
  expect(camera.lens.distance / size).toBeCloseTo(Math.exp(-0.22), 3);
  expect(onScreen(point).x).toBeCloseTo(400, 2);
});

test('zooming_in_the_dotted_view_changes_the_place', () => {
  const { camera, wheel, settle, tell } = office();
  camera.view('dots', 1);
  camera.go({ level: 'floor' });
  settle(3);
  for (let turn = 0; turn < 20 && !tell.moved.mock.calls.length; turn += 1) {
    wheel(320, 180, 100);
    settle(0.5);
  }
  expect(tell.moved).toHaveBeenCalledWith({ level: 'overview' });
  expect(camera.place).toEqual({ level: 'overview' });
});

describe('room_can_be_picked_with_a_finger', () => {
  const tap = (send: ReturnType<typeof office>['send'], x: number, y: number) => {
    const finger = { pointerType: 'touch' };
    send('pointerdown', x, y, finger);
    send('pointerup', x, y, finger);
  };

  test('room_below', () => {
    const { send, screenOf, camera, tell } = office();
    const at = screenOf(7, 0, 15);
    tap(send, at.x, at.y);
    expect(camera.place).toEqual({ level: 'room', room: 'dev' });
    expect(tell.moved).toHaveBeenCalledWith({ level: 'room', room: 'dev' });
  });

  test('a_person_within_a_finger', () => {
    const { send, screenOf, tell } = office(figureAt('kai', 7, 15));
    const at = screenOf(7, 1.1, 15);
    tap(send, at.x + 40, at.y);
    expect(tell.picked).toHaveBeenCalledWith({ kind: 'person', id: 'kai' });
  });

  test('a_desk_before_the_room', () => {
    // the desk of the allrounder, its owner away
    desks['p-7'] = 'allrounder';
    const { send, screenOf, camera, tell, settle } = office(figureAt('p-7', 30, 28));
    camera.go({ level: 'room', room: 'dev' });
    settle(3);
    const at = screenOf(2.4, 0.73, 12.1);
    tap(send, at.x, at.y);
    expect(tell.picked).toHaveBeenCalledWith({ kind: 'desk', id: 'p-7' });
  });

  test('a_desk_of_nobody_is_part_of_the_room', () => {
    const { send, screenOf, camera, tell, settle } = office(figureAt('p-8', 30, 28));
    desks['p-8'] = 'devops';
    camera.go({ level: 'room', room: 'dev' });
    settle(3);
    const at = screenOf(2.4, 0.73, 12.1);
    tap(send, at.x, at.y);
    expect(tell.picked).not.toHaveBeenCalled();
  });

  test('a_walk_sends_the_ceo_there', () => {
    const { send, screenOf, camera, sim, tell, settle } = office(figureAt('ceo', 7, 8));
    camera.go({ level: 'walk' });
    settle(3);
    const at = screenOf(9, 0, 8);
    tap(send, at.x, at.y);
    expect(sim.walkTo).toHaveBeenCalledWith(expect.closeTo(9, 3), expect.closeTo(8, 3));
    expect(tell.moved).not.toHaveBeenCalled();
  });
});

test('a_mouse_shows_what_it_is_over', () => {
  const { send, screenOf, tell, input, canvas } = office(figureAt('kai', 7, 15));
  const at = screenOf(7, 1.1, 15);
  send('pointermove', at.x, at.y, { buttons: 0 });
  expect(tell.hovered).toHaveBeenLastCalledWith({ kind: 'person', id: 'kai' });
  expect(canvas.style.cursor).toBe('pointer');
  expect(input.pointer).toEqual({ x: at.x, y: at.y });
  send('pointerleave', 0, 0);
  expect(tell.hovered).toHaveBeenLastCalledWith(null);
  expect(input.pointer).toBeNull();
});

test('destroy_takes_everything_back', () => {
  const { send, tell, input, canvas, screenOf } = office(figureAt('kai', 7, 15));
  expect(canvas.style.touchAction).toBe('none');
  input.destroy();
  const at = screenOf(7, 1.1, 15);
  send('pointerdown', at.x, at.y);
  send('pointerup', at.x, at.y);
  expect(tell.picked).not.toHaveBeenCalled();
  expect(canvas.style.touchAction).toBe('');
});

const key = (keys: OfficeKeys, name: string) => keys.list.find((entry) => entry.key === name)!;

test('keys_walk_in_the_direction_of_the_view', () => {
  const { keys, sim, camera, tell, settle } = office(figureAt('ceo', 7, 8));
  key(keys, 'd').run(true);
  expect(camera.place).toEqual({ level: 'walk' });
  expect(tell.moved).toHaveBeenCalledWith({ level: 'walk' });
  settle(3);
  keys.step();
  const azimuth = camera.lens.azimuth;
  expect(sim.steer).toHaveBeenLastCalledWith({
    x: expect.closeTo(Math.cos(azimuth)),
    z: expect.closeTo(-Math.sin(azimuth)),
    run: false,
  });
  key(keys, 'Shift').run(true);
  expect(sim.steer).toHaveBeenLastCalledWith(expect.objectContaining({ run: true }));
  keys.release();
  expect(sim.steer).toHaveBeenLastCalledWith(null);
  sim.steer.mockClear();
  keys.step();
  expect(sim.steer).not.toHaveBeenCalled();
});

test('shift_is_not_heard_while_the_office_rests', () => {
  const { keys, sim } = office(figureAt('ceo', 7, 8));
  keys.rest(true);
  key(keys, 'Shift').run(true);
  keys.rest(false);
  key(keys, 'w').run(true);
  expect(sim.steer).toHaveBeenLastCalledWith(expect.objectContaining({ run: false }));
});

test('the_other_keys', () => {
  const { keys, camera, tell, settle } = office(figureAt('mira', 24, 11));
  key(keys, 'v').run(true);
  expect(tell.switchView).toHaveBeenCalled();
  key(keys, 'e').run(true);
  expect(tell.picked).toHaveBeenCalledWith({ kind: 'person', id: 'mira' });
  camera.go({ level: 'person', person: 'mira' });
  key(keys, 'Escape').run(true);
  expect(camera.place).toEqual({ level: 'room', room: 'quality' });
  key(keys, 'Escape').run(true);
  expect(camera.place).toEqual({ level: 'overview' });
  const before = camera.distance;
  key(keys, '+').run(true);
  expect(camera.distance).toBeLessThan(before);
  settle(3);
  const x = camera.lens.x;
  key(keys, 'ArrowRight').run(true);
  settle(3);
  expect(camera.lens.x).toBeGreaterThan(x);
  expect(keys.list.every((entry) => entry.name)).toBe(true);
});

test('keys_do_nothing_while_typing', () => {
  const { keys, camera, sim, tell } = office(figureAt('ceo', 7, 8));
  const field = document.createElement('input');
  document.body.append(field);
  field.focus();
  for (const entry of keys.list) entry.run(true);
  expect(camera.place).toEqual({ level: 'overview' });
  expect(sim.greet).not.toHaveBeenCalled();
  expect(sim.steer).not.toHaveBeenCalled();
  expect(tell.switchView).not.toHaveBeenCalled();
});

test.for(['checkbox', 'radio'])('a_%s_is_no_writing_field', (type) => {
  const { keys, camera, tell } = office(figureAt('ceo', 7, 8));
  const box = document.createElement('input');
  box.type = type;
  document.body.append(box);
  box.focus();

  key(keys, 'v').run(true);
  expect(tell.switchView).toHaveBeenCalled();
  key(keys, 'w').run(true);
  expect(camera.place).toEqual({ level: 'walk' });
  key(keys, 'w').run(false);
  key(keys, 'Escape').run(true);
  expect(camera.place.level).not.toBe('walk');
});

test('the_other_finger_drags_on_after_a_pinch', () => {
  const { send, camera, settle, onScreen } = office();
  const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
  send('pointerdown', 270, 180, finger(1));
  send('pointerdown', 370, 180, finger(2));
  send('pointerup', 370, 180, finger(2));
  const point = camera.floorAt(270, 180)!;
  send('pointermove', 300, 200, finger(1));
  settle(1 / 60);
  expect(onScreen(point).x).toBeCloseTo(300, 2);
  expect(onScreen(point).y).toBeCloseTo(200, 2);
});

test('a_pinch_changes_the_place_once_in_the_dotted_view', () => {
  const { send, camera, settle, tell } = office();
  camera.view('dots', 1);
  camera.go({ level: 'floor' });
  settle(3);
  const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
  send('pointerdown', 220, 180, finger(1));
  send('pointerdown', 420, 180, finger(2));
  for (let step = 1; step <= 30; step += 1) {
    send('pointermove', 220 + step * 3, 180, finger(1));
    send('pointermove', 420 - step * 3, 180, finger(2));
    settle(1 / 60);
  }
  expect(tell.moved.mock.calls).toEqual([[{ level: 'overview' }]]);
});

test.for([
  ['seven_pixels_are_a_drag', 7, 0, 0, false],
  ['a_mouse_reaches_thirty_pixels', 0, 40, 0, false],
  ['a_figure_is_taller_than_wide', 0, 0, -45, true],
  ['the_right_button_picks_nothing', 0, 0, 0, false],
] as const)('%s', ([name, drag, aside, above, picks]) => {
  const { send, screenOf, tell } = office(figureAt('kai', 7, 15));
  const at = screenOf(7, 1.1, 15);
  const button = name === 'the_right_button_picks_nothing' ? 2 : 0;
  send('pointerdown', at.x + aside, at.y + above, { button });
  if (drag) send('pointermove', at.x + aside + drag, at.y + above);
  send('pointerup', at.x + aside + drag, at.y + above, { button });
  expect(tell.picked.mock.calls.length > 0).toBe(picks);
});

test('nobody_is_picked_behind_the_camera', () => {
  const kai = figureAt('kai', 7, 15);
  const hidden = { ...figureAt('mira', 0, 0) };
  const { send, screenOf, camera, tell, settle } = office(kai, hidden);
  camera.go({ level: 'person', person: 'kai' });
  settle(3);
  const eye = camera.three.position;
  Object.assign(hidden, { x: 2 * eye.x - 7, z: 2 * eye.z - 15 });
  const at = screenOf(hidden.x, 1.1, hidden.z);
  expect(at.depth).toBeGreaterThan(1);
  send('pointerdown', at.x, at.y);
  send('pointerup', at.x, at.y);
  expect(tell.picked).not.toHaveBeenCalledWith({ kind: 'person', id: 'mira' });
});

test('a_third_finger_does_nothing', () => {
  const { send, camera, settle } = office();
  const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
  send('pointerdown', 270, 180, finger(1));
  send('pointerdown', 370, 180, finger(2));
  send('pointerdown', 320, 100, finger(3));
  send('pointerup', 270, 180, finger(1));
  send('pointerup', 370, 180, finger(2));
  settle(3);
  const rest = { ...camera.lens };
  send('pointermove', 400, 250, finger(3));
  settle(1);
  expect(camera.lens.x).toBeCloseTo(rest.x, 3);
});

test('the_right_button_tilts', () => {
  const { send, camera, settle } = office();
  const before = camera.lens.polar;
  const right = { button: 2, buttons: 2 };
  send('pointerdown', 300, 200, right);
  send('pointermove', 300, 240, right);
  settle(1 / 60);
  expect(camera.lens.polar).toBeCloseTo(before - 0.2, 6);
});

test.for([
  ['pixels', { deltaY: -100 }, -0.11],
  ['lines', { deltaY: -3, deltaMode: WheelEvent.DOM_DELTA_LINE }, -0.0528],
  ['a touchpad pinch', { deltaY: -10, ctrlKey: true }, -0.1],
  ['a wheel with ctrl', { deltaY: -100, ctrlKey: true }, -0.25],
] as const)('the_wheel_in_%s', ([, over, exponent]) => {
  const { canvas, camera } = office();
  const before = camera.distance;
  const event = new WheelEvent('wheel', { cancelable: true, ...over });
  expect(canvas.dispatchEvent(event)).toBe(false);
  expect(camera.distance / before).toBeCloseTo(Math.exp(exponent), 6);
});

test('the_canvas_has_no_menu', () => {
  const { canvas } = office();
  expect(canvas.dispatchEvent(new MouseEvent('contextmenu', { cancelable: true }))).toBe(false);
});

test('destroy_lets_go_of_the_window', () => {
  const added = vi.spyOn(window, 'addEventListener');
  const { input } = office();
  const signals = added.mock.calls.map(
    ([, , options]) => (options as AddEventListenerOptions)?.signal,
  );
  added.mockRestore();
  input.destroy();
  expect(signals.length).toBeGreaterThan(0);
  expect(signals.every((signal) => signal?.aborted)).toBe(true);
});

test('letting_go_of_a_key_counts_while_typing', () => {
  const { keys, sim } = office(figureAt('ceo', 7, 8));
  key(keys, 'w').run(true);
  const field = document.createElement('input');
  document.body.append(field);
  field.focus();
  key(keys, 'w').run(false);
  expect(sim.steer).toHaveBeenLastCalledWith(null);
});

test.for([
  ['ArrowRight', -1, 0],
  ['ArrowLeft', 1, 0],
  ['ArrowUp', 0, 1],
  ['ArrowDown', 0, -1],
] as const)('%s_moves_the_view_that_way', ([name, x, y]) => {
  const { keys, camera, settle, screenOf } = office();
  const middle = { x: camera.lens.x, z: camera.lens.z };
  key(keys, name).run(true);
  settle(3);
  const seen = screenOf(middle.x, 0, middle.z);
  const moved = { x: seen.x - 320, y: seen.y - 180 };
  expect(Math.sign(Math.round(moved.x)) + 0).toBe(x);
  expect(Math.sign(Math.round(moved.y / 4)) + 0).toBe(y);
});

test('escape_in_the_dotted_view_goes_over_the_floor', () => {
  const { keys, camera, settle } = office();
  camera.view('dots', 1);
  camera.go({ level: 'room', room: 'dev' });
  settle(1);
  key(keys, 'Escape').run(true);
  expect(camera.place).toEqual({ level: 'floor' });
  key(keys, 'Escape').run(true);
  expect(camera.place).toEqual({ level: 'overview' });
});

test('plus_leads_from_the_floor_into_a_room', () => {
  const { keys, camera, settle } = office();
  camera.view('dots', 1);
  camera.go({ level: 'floor' });
  settle(3);
  for (let press = 0; press < 6 && camera.place.level === 'floor'; press += 1) {
    key(keys, '+').run(true);
    settle(0.5);
  }
  expect(camera.place.level).toBe('room');
});

describe('steered', () => {
  function heard(...figures: ReturnType<typeof figureAt>[]) {
    const made = office(...figures);
    const steered = vi.fn();
    made.camera.steered = steered;
    return { ...made, steered };
  }

  test('a_drag_says_it_once', () => {
    const { send, steered, settle } = heard();
    send('pointerdown', 300, 200);
    for (let step = 1; step <= 5; step += 1) {
      send('pointermove', 300 + step * 9, 200);
      settle(1 / 60);
    }
    send('pointerup', 345, 200);
    expect(steered).toHaveBeenCalledTimes(1);
  });

  test('once_for_every_place', () => {
    const { wheel, camera, steered, settle } = heard();
    wheel(320, 180, -20);
    settle(1 / 60);
    wheel(320, 180, -20);
    expect(steered).toHaveBeenCalledTimes(1);
    camera.go({ level: 'room', room: 'dev' });
    expect(steered).toHaveBeenCalledTimes(1);
    wheel(320, 180, -20);
    expect(steered).toHaveBeenCalledTimes(2);
  });

  test.for(['ArrowLeft', 'ArrowUp', '+', '-'])('the_key_%s_says_it', (name) => {
    const { keys, steered } = heard();
    key(keys, name).run(true);
    expect(steered).toHaveBeenCalledTimes(1);
  });

  test('a_turn_at_a_person_says_it', () => {
    const { send, camera, steered, settle } = heard(figureAt('kai', 10, 12));
    camera.go({ level: 'person', person: 'kai' });
    settle(3);
    send('pointerdown', 300, 200);
    send('pointermove', 350, 200);
    expect(steered).toHaveBeenCalledTimes(1);
  });

  test('a_pinch_says_it', () => {
    const { send, steered } = heard();
    const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
    send('pointerdown', 270, 180, finger(1));
    send('pointerdown', 370, 180, finger(2));
    send('pointermove', 250, 180, finger(1));
    send('pointermove', 390, 180, finger(2));
    expect(steered).toHaveBeenCalledTimes(1);
  });

  test('a_sideways_wheel_takes_nothing', () => {
    const { canvas, steered } = heard();
    canvas.dispatchEvent(new WheelEvent('wheel', { deltaX: 40, deltaY: 0, cancelable: true }));
    expect(steered).not.toHaveBeenCalled();
  });

  test('two_fingers_that_rest_take_nothing', () => {
    const { send, steered } = heard();
    const finger = (id: number) => ({ pointerId: id, pointerType: 'touch' });
    send('pointerdown', 270, 180, finger(1));
    send('pointerdown', 370, 180, finger(2));
    send('pointermove', 270, 180, finger(1));
    send('pointermove', 370, 180, finger(2));
    send('pointerup', 370, 180, finger(2));
    send('pointermove', 270, 180, finger(1));
    expect(steered).not.toHaveBeenCalled();
  });

  test('a_click_and_the_way_to_a_place_say_nothing', () => {
    const { send, keys, camera, steered, screenOf, settle } = heard(figureAt('ceo', 7, 8));
    const at = screenOf(12, 0, 15);
    send('pointerdown', at.x, at.y);
    send('pointerup', at.x, at.y);
    settle(1);
    key(keys, 'w').run(true);
    key(keys, 'w').run(false);
    key(keys, 'Escape').run(true);
    camera.go({ level: 'overview' });
    expect(steered).not.toHaveBeenCalled();
  });
});

test('two_fingers_on_names_are_a_pinch', () => {
  const names = document.body.appendChild(document.createElement('div'));
  const canvas = document.body.appendChild(document.createElement('canvas'));
  const got: number[] = [];
  canvas.addEventListener('pointerdown', (event) => got.push(event.pointerId));
  cleanup.push(passThrough(names, canvas));
  const press = (pointerId: number) =>
    names.dispatchEvent(new PointerEvent('pointerdown', { pointerId, pointerType: 'touch' }));
  press(1);
  expect(got).toEqual([]);
  press(2);
  expect(got).toEqual([1, 2]);
});
