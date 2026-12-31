import { BufferAttribute, type BufferGeometry, type Texture } from 'three';
import { pace } from '../../motion/pace';
import { pull, settle, type Spring } from '../../motion/spring';
import type { Cones, Light, ScreenPlace } from './kit';
import { LightMap } from './lightMap';
import { mapTexture } from './shared';
import type { ScreenMesh } from './surfaces/screenMesh';

export interface LampSet {
  lights: readonly Light[];
  cones: { spans: Cones['spans']; geometry: BufferGeometry }[];
  screens: ScreenMesh;
  places: readonly ScreenPlace[];
}

const paintEvery = 3; // frames while something fades
const atOnce = 100; // seconds, any spring has arrived by then

// the light of a desk follows whether somebody works there
export class Lamps {
  readonly texture: Texture;
  readonly #map: LightMap;
  readonly #cones: LampSet['cones'];
  readonly #screens: ScreenMesh;
  readonly #levels = new Map<string, Spring>();
  readonly #unpainted = new Set<string>();
  #frames = 0;
  #first = true;

  constructor({ lights, cones, screens, places }: LampSet) {
    const canvas = document.createElement('canvas');
    this.#map = new LightMap(canvas, lights);
    this.#map.paint();
    this.texture = mapTexture(canvas);
    this.#cones = cones;
    this.#screens = screens;
    const spans = cones.flatMap((one) => one.spans);
    for (const { owner } of [...lights, ...spans, ...places])
      if (owner) this.#levels.set(owner, { value: 1, speed: 0 });
  }

  step(active: ReadonlySet<string>, seconds: number, jump: boolean): void {
    const now = jump || this.#first;
    this.#first = false;
    for (const [owner, level] of this.#levels) {
      const goal = active.has(owner) ? 1 : 0;
      this.#screens.set(owner, goal === 1);
      if (level.value === goal && level.speed === 0) continue;
      if (now) settle(level, goal);
      else pull(level, goal, pace.lightRate, seconds);
      if (Math.abs(level.value - goal) < 0.01) settle(level, goal);
      this.#unpainted.add(owner);
    }
    this.#screens.step(now ? atOnce : seconds);
    this.#paint(now);
  }

  #paint(now: boolean): void {
    if (!this.#unpainted.size) return;
    const fading = [...this.#unpainted].some((owner) => this.#levels.get(owner)!.speed !== 0);
    this.#frames += 1;
    if (!now && fading && this.#frames % paintEvery) return;
    for (const owner of this.#unpainted) this.#map.set(owner, this.#levels.get(owner)!.value);
    if (this.#map.paint()) this.texture.needsUpdate = true;
    this.#light(this.#unpainted);
    this.#unpainted.clear();
  }

  #light(owners: ReadonlySet<string>): void {
    for (const { spans, geometry } of this.#cones) {
      const on = geometry.getAttribute('on') as BufferAttribute;
      for (const { owner, start, count } of spans) {
        if (!owners.has(owner)) continue;
        const { value } = this.#levels.get(owner)!;
        for (let vertex = start; vertex < start + count; vertex += 1) on.setX(vertex, value);
        on.needsUpdate = true;
      }
    }
  }
}
