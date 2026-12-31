import { roomAt } from '../floor/rooms';
import type { Place, Target } from '../office';
import type { Grip, OfficeCamera } from './camera';
import { stepLevel, zoomBy } from './levels';
import { pick, type Pickable } from './pick';
import type { ScreenPoint } from './projection';

export interface InputTell {
  picked(target: Target): void;
  moved(place: Place): void;
  hovered(target: Target | null): void;
}

export type InputSim = Pickable & { walkTo(x: number, z: number): void };

export const clickSlack = 6; // pixels a press may wander
const mouseReach = 30;
const fingerReach = 44;
const strongestZoom = 0.25; // of the exponent, for one wheel event

interface Finger {
  start: ScreenPoint;
  at: ScreenPoint;
  turns: boolean;
  touch: boolean;
}

interface Pair {
  middle: ScreenPoint;
  span: number;
  angle: number;
}

type Gesture =
  | { kind: 'press' }
  | { kind: 'drag'; grip: Grip | null }
  | { kind: 'turn' }
  | { kind: 'pinch'; grip: Grip | null; pair: Pair }
  | { kind: 'spent' }; // waits until all fingers are up

const same = (a: ScreenPoint, b: ScreenPoint) => a.x === b.x && a.y === b.y;

export class OfficeInput {
  pointer: ScreenPoint | null = null;

  private readonly fingers = new Map<number, Finger>();
  private readonly listening = new AbortController();
  private gesture: Gesture = { kind: 'press' };
  private over: string | null = null;
  private resting = false;

  constructor(
    private readonly canvas: HTMLCanvasElement,
    private readonly camera: OfficeCamera,
    private readonly sim: InputSim,
    private readonly tell: InputTell,
  ) {
    const { signal } = this.listening;
    const on = <K extends keyof HTMLElementEventMap>(
      type: K,
      run: (event: HTMLElementEventMap[K]) => void,
    ) => canvas.addEventListener(type, run, { signal, passive: false });

    on('pointerdown', (event) => this.down(event));
    on('pointermove', (event) => this.move(event));
    on('pointerup', (event) => this.up(event));
    on('pointercancel', () => this.end());
    on('lostpointercapture', (event) => this.fingers.has(event.pointerId) && this.end());
    on('pointerleave', () => this.hover(null));
    on('wheel', (event) => this.wheel(event));
    on('contextmenu', (event) => event.preventDefault());
    window.addEventListener('blur', () => this.end(), { signal });
    canvas.style.touchAction = 'none';
  }

  destroy(): void {
    this.listening.abort();
    this.end();
    this.canvas.style.touchAction = '';
    this.canvas.style.cursor = '';
  }

  rest(resting: boolean): void {
    this.resting = resting;
    if (!resting) return;
    this.end();
    this.pointer = null;
  }

  private where(event: MouseEvent): ScreenPoint {
    const { left, top } = this.canvas.getBoundingClientRect();
    return { x: event.clientX - left, y: event.clientY - top };
  }

  private down(event: PointerEvent): void {
    if (this.resting || this.fingers.size >= 2) return;
    const at = this.where(event);
    const { level } = this.camera.place;
    const turns = event.button === 2 || event.shiftKey || level === 'person' || level === 'walk';
    const touch = event.pointerType === 'touch';
    this.canvas.setPointerCapture(event.pointerId);
    this.fingers.set(event.pointerId, { start: at, at, turns, touch });

    if (this.fingers.size === 1) this.gesture = { kind: 'press' };
    else if (this.gesture.kind !== 'spent') this.startPinch();
  }

  private move(event: PointerEvent): void {
    if (this.resting) return;
    const finger = this.fingers.get(event.pointerId);
    const at = this.where(event);
    if (event.pointerType === 'mouse') this.pointer = at;
    if (!finger) return event.pointerType === 'mouse' ? this.hover(at) : undefined;
    if (event.pointerType === 'mouse' && !event.buttons) return this.end();

    const from = finger.at;
    finger.at = at;
    const gesture = this.gesture;
    if (gesture.kind === 'pinch') return this.pinch(gesture);
    if (gesture.kind === 'press') {
      if (Math.hypot(at.x - finger.start.x, at.y - finger.start.y) < clickSlack) return;
      this.startDrag(finger);
      this.follow(finger, finger.start);
    } else this.follow(finger, from);
  }

  private startDrag({ start, turns }: Finger): void {
    this.gesture = turns ? { kind: 'turn' } : { kind: 'drag', grip: this.camera.grip(start) };
  }

  private follow({ at }: Finger, from: ScreenPoint): void {
    if (same(from, at)) return;
    const gesture = this.gesture;
    if (gesture.kind === 'turn') this.camera.turn((from.x - at.x) * 0.006, (from.y - at.y) * 0.005);
    if (gesture.kind === 'drag' && gesture.grip) this.camera.carry(gesture.grip, at);
  }

  private pair(): Pair {
    const [one, two] = [...this.fingers.values()].map((finger) => finger.at) as [
      ScreenPoint,
      ScreenPoint,
    ];
    return {
      middle: { x: (one.x + two.x) / 2, y: (one.y + two.y) / 2 },
      span: Math.hypot(two.x - one.x, two.y - one.y) || 1,
      angle: Math.atan2(two.y - one.y, two.x - one.x),
    };
  }

  private startPinch(): void {
    const pair = this.pair();
    const grip = this.camera.grip(pair.middle);
    this.camera.release();
    this.gesture = { kind: 'pinch', grip, pair };
  }

  private pinch(gesture: Extract<Gesture, { kind: 'pinch' }>): void {
    const last = gesture.pair;
    const now = (gesture.pair = this.pair());
    const factor = last.span / now.span;
    const twist = now.angle - last.angle;
    // fingers that only rest take nothing
    if (factor === 1 && !twist && same(now.middle, last.middle)) return;
    this.camera.stretch(factor);
    this.camera.turn(Math.atan2(Math.sin(twist), Math.cos(twist)), 0);
    if (gesture.grip) this.camera.carry(gesture.grip, now.middle);
    if (factor !== 1 && stepLevel(this.camera, factor < 1, now.middle, this.tell.moved))
      this.gesture = { kind: 'spent' };
  }

  private up(event: PointerEvent): void {
    const finger = this.fingers.get(event.pointerId);
    if (!finger) return;
    this.fingers.delete(event.pointerId);
    this.camera.release();
    if (this.fingers.size) return this.goOn();
    const clicked = this.gesture.kind === 'press' && event.button !== 2;
    if (clicked) this.click(this.where(event), finger.touch);
  }

  // one finger of a pinch is left, it drags from where it is
  private goOn(): void {
    if (this.gesture.kind !== 'pinch') return;
    const [left] = this.fingers.values();
    this.startDrag({ ...left!, start: left!.at });
  }

  private end(): void {
    if (!this.fingers.size) return;
    this.fingers.clear();
    this.camera.release();
  }

  private click(at: ScreenPoint, touch: boolean): void {
    const target = pick(this.camera, this.sim, at, touch ? fingerReach : mouseReach);
    if (target) return this.tell.picked(target);

    const point = this.camera.floorAt(at.x, at.y);
    if (!point) return;
    if (this.camera.place.level === 'walk') return this.sim.walkTo(point.x, point.z);
    const room = roomAt(point.x, point.z);
    if (!room) return;
    const place: Place = { level: 'room', room: room.id };
    this.camera.go(place);
    this.tell.moved(place);
  }

  private hover(at: ScreenPoint | null): void {
    this.pointer = at;
    const target = at && pick(this.camera, this.sim, at, mouseReach);
    this.canvas.style.cursor = target ? 'pointer' : '';
    const over = target ? `${target.kind}:${target.id}` : null;
    if (over === this.over) return;
    this.over = over;
    this.tell.hovered(target);
  }

  private wheel(event: WheelEvent): void {
    event.preventDefault();
    if (this.resting || !event.deltaY) return;
    const lines = event.deltaMode === WheelEvent.DOM_DELTA_LINE ? 16 : 1;
    // a pinch on a touchpad arrives as a wheel with ctrl and small steps
    const asked = event.deltaY * lines * (event.ctrlKey ? 0.01 : 0.0011);
    const factor = Math.exp(Math.max(-strongestZoom, Math.min(strongestZoom, asked)));
    zoomBy(this.camera, factor, this.where(event), this.tell.moved);
  }
}
