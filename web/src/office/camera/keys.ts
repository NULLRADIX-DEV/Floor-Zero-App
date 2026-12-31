import { writingFields } from '../../parts/fields';
import { roomAt } from '../floor/rooms';
import type { OfficeKey, Place, Target } from '../office';
import { spreads } from './shots';
import type { OfficeCamera } from './camera';
import { homeOf, zoomBy } from './levels';

export interface KeyTell {
  picked(target: Target): void;
  moved(place: Place): void;
  switchView(): void;
}

export interface KeySim {
  figure(id: string): { x: number; z: number } | null;
  steer(input: { x: number; z: number; run: boolean } | null): void;
  greet(): string | null;
}

type Heading = 'w' | 'a' | 's' | 'd';

export class OfficeKeys {
  readonly list: readonly OfficeKey[];

  private readonly held = new Set<Heading>();
  private running = false;
  private steering = false;
  private resting = false;

  constructor(
    private readonly camera: OfficeCamera,
    private readonly sim: KeySim,
    private readonly tell: KeyTell,
  ) {
    this.list = [
      this.press('v', 'Ansicht wechseln', () => tell.switchView()),
      this.walking('w', 'Vorwärts gehen'),
      this.walking('a', 'Nach links gehen'),
      this.walking('s', 'Rückwärts gehen'),
      this.walking('d', 'Nach rechts gehen'),
      {
        key: 'Shift',
        name: 'Rennen',
        hold: true,
        run: (down) => this.hurry(down && !this.deaf()),
      },
      this.press('e', 'Jemanden ansprechen', () => this.talk()),
      this.press('Escape', 'Einen Schritt zurück', () => this.back()),
      this.press('+', 'Näher heran', () => this.zoom(1 / 1.2)),
      this.press('-', 'Weiter weg', () => this.zoom(1.2)),
      this.press('ArrowLeft', 'Blick nach links', () => this.look(-1, 0)),
      this.press('ArrowRight', 'Blick nach rechts', () => this.look(1, 0)),
      this.press('ArrowUp', 'Blick nach oben', () => this.look(0, -1)),
      this.press('ArrowDown', 'Blick nach unten', () => this.look(0, 1)),
    ];
  }

  // called once per frame: the direction turns with the view
  step(): void {
    const x = Number(this.held.has('d')) - Number(this.held.has('a'));
    const z = Number(this.held.has('s')) - Number(this.held.has('w'));
    if (!x && !z) {
      if (this.steering) this.sim.steer(null);
      this.steering = false;
      return;
    }
    const length = Math.hypot(x, z);
    const cos = Math.cos(this.camera.lens.azimuth);
    const sin = Math.sin(this.camera.lens.azimuth);
    this.steering = true;
    this.sim.steer({
      x: (x * cos + z * sin) / length,
      z: (z * cos - x * sin) / length,
      run: this.running,
    });
  }

  release(): void {
    this.held.clear();
    this.running = false;
    this.step();
  }

  rest(resting: boolean): void {
    this.resting = resting;
    if (resting) this.release();
  }

  private deaf(): boolean {
    return this.resting || typing();
  }

  private press(key: string, name: string, act: () => void): OfficeKey {
    return { key, name, run: (down) => void (down && !this.deaf() && act()) };
  }

  private walking(key: Heading, name: string): OfficeKey {
    const run = (down: boolean) => {
      if (down && this.deaf()) return;
      if (down) this.walk(key);
      else this.held.delete(key);
      this.step();
    };
    return { key, name, hold: true, run };
  }

  private walk(key: Heading): void {
    this.held.add(key);
    if (this.camera.place.level !== 'walk') this.go({ level: 'walk' });
  }

  private hurry(on: boolean): void {
    this.running = on;
    this.step();
  }

  private go(place: Place): void {
    this.camera.go(place);
    this.tell.moved(place);
  }

  private talk(): void {
    const id = this.sim.greet();
    if (id !== null) this.tell.picked({ kind: 'person', id });
  }

  private back(): void {
    const { place, shown } = this.camera;
    if (place.level === 'overview') return;
    if (place.level === 'floor') return this.go({ level: 'overview' });
    const figure = place.level === 'person' ? this.sim.figure(place.person) : null;
    const room = figure && roomAt(figure.x, figure.z);
    this.go(room ? { level: 'room', room: room.id } : homeOf(shown));
  }

  private zoom(factor: number): void {
    zoomBy(this.camera, factor, null, this.tell.moved);
  }

  private look(right: number, down: number): void {
    const { level } = this.camera.place;
    if (level === 'person' || level === 'walk') return this.camera.swing(right * 0.3, down * 0.15);
    const far = this.camera.distance * spreads.solid * 0.25;
    const cos = Math.cos(this.camera.lens.azimuth);
    const sin = Math.sin(this.camera.lens.azimuth);
    this.camera.slide((right * cos + down * sin) * far, (down * cos - right * sin) * far);
  }
}

function typing(): boolean {
  const field = document.activeElement;
  if (!(field instanceof HTMLElement)) return false;
  return field.matches(writingFields) || field.isContentEditable;
}
