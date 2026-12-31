import type { BufferGeometry, Mesh, Object3D, ShaderMaterial } from 'three';
import { pace } from '../../../motion/pace';
import { pull, settle, type Spring } from '../../../motion/spring';
import { spreads } from '../../camera/shots';
import type { OfficeScene } from '../../scene/scene';
import type { Figure } from '../../sim/shapes';
import type { Frame, OfficeView } from '../view';
import { DottedPerson } from './person';
import { DotPoints } from './points';
import { createDotShaders } from './shaders';

export interface DottedView extends OfficeView {
  burst(person: string): void;
  news(): boolean;
}

const clamp = (value: number, from: number, to: number) => Math.min(Math.max(value, from), to);

class Dots implements DottedView {
  readonly id = 'dots';
  readonly spread = spreads.dots;
  readonly ready: Promise<void>;
  readonly #shaders;
  readonly #people = new Map<string, DottedPerson>();
  #office: DotPoints[] = [];
  // not yet on the graphics card, one a step so no picture waits for all
  readonly #unsent = new Set<Object3D>();
  readonly #sent = new WeakSet<Object3D>();
  readonly #there: Spring = { value: 0, speed: 0 };
  #loading = false;
  #gone = false;
  #part = 0;
  #fresh = false; // points have arrived since the last asking
  readonly #dim: Spring = { value: 0, speed: 0 };

  constructor(private readonly scene: OfficeScene) {
    this.#shaders = createDotShaders(scene.shared);
    this.ready = this.#load();
  }

  share(part: number): void {
    this.#part = part;
    this.scene.shared.dots.value = part;
    this.#show();
  }

  step(frame: Frame): void {
    const { scene } = this;
    const { shared } = scene;
    // a lost context has emptied the scene, the points are made again
    if (!this.#loading && this.#office.some((points) => !points.object.parent)) void this.#load();
    this.#meet(frame.company.figures);
    for (const [id, person] of this.#people) {
      const figure = frame.company.figure(id)!;
      const drawn = person.points !== null && this.#sent.has(person.points);
      person.step(figure.awake, frame.hovered === id, frame.seconds, frame.motion, drawn);
      person.zoom(frame.zoom);
    }
    const { room } = frame;
    if (room) shared.room.value.set(room.left, room.back, room.right, room.front);
    const goal = room ? 1 : 0;
    if (!frame.motion || frame.seconds === 0) settle(this.#dim, goal);
    else pull(this.#dim, goal, pace.dimRate, frame.seconds);
    shared.dim.value = this.#dim.value * this.#part;
    this.#aim(frame);
    this.#fadeIn(frame);
    for (const points of this.#office) points.zoom(frame.zoom);
    this.#show();
    this.#send();
  }

  news(): boolean {
    const fresh = this.#fresh;
    this.#fresh = false;
    const rising = this.#office.length > 0 && this.#there.value < 0.99;
    return fresh || this.#unsent.size > 0 || rising;
  }

  burst(person: string): void {
    this.#people.get(person)?.burst();
  }

  destroy(): void {
    this.#gone = true;
    this.share(0);
    this.scene.shared.dim.value = 0;
    this.#clearOffice();
    for (const person of this.#people.values()) person.dispose();
    this.#people.clear();
    this.#shaders.still.dispose();
  }

  async #load(): Promise<void> {
    this.#loading = true;
    this.#clearOffice();
    // a destroyed office closes the workshop on whoever still waits
    const clouds = await this.scene.loadDots().catch((error: unknown) => {
      if (!this.#gone) throw error;
    });
    if (!clouds || this.#gone) return;
    const { three } = this.scene;
    for (const [name, cloud] of Object.entries(clouds)) {
      const points = new DotPoints(cloud, this.#shaders.still);
      // a cloud of its own hangs on the piece of the same name
      const parent = three.getObjectByName(name) ?? three;
      const first = this.#office.push(points) === 1;
      this.#unsent.add(points.object);
      // the first one brings the shader of all along
      if (!first) parent.add(points.object);
      else if (!(await this.scene.prepare(points.object, parent))) {
        this.#loading = false;
        return;
      }
      if (this.#gone) return this.#clearOffice();
    }
    this.#show();
    this.#loading = false;
    this.#fresh = true;
    await this.scene.arrived();
    if (this.#gone) return;
    this.#meet(this.scene.figures);
    await Promise.all([...this.#people.values()].map((person) => person.ready));
  }

  // bodies come, go and are swapped for new looks
  #meet(figures: readonly Figure[]): void {
    const present = new Set<string>();
    for (const { id } of figures) {
      const mesh = this.scene.figureMesh(id);
      if (!mesh) continue;
      present.add(id);
      const known = this.#people.get(id);
      if (known?.figure === mesh) continue;
      known?.dispose();
      const person = new DottedPerson(
        id,
        mesh,
        this.#shaders,
        this.scene.workshop,
        (points, body) => this.scene.prepare(points, body),
      );
      person.show(this.#part > 0);
      this.#people.set(id, person);
      void person.ready.then(() => {
        if (person.points) this.#unsent.add(person.points);
        this.#fresh = true;
      });
    }
    for (const [id, person] of this.#people)
      if (!present.has(id)) {
        person.dispose();
        this.#people.delete(id);
      }
  }

  #aim({ width, height, ratio, zoom, lens, pointer, motion }: Frame): void {
    const { dots } = this.#shaders;
    dots.uView.value.set(width, height);
    dots.uRatio.value = ratio;
    dots.uSize.value = clamp(zoom / 48, 0.92, 1.9);
    dots.uName.value = clamp(lens.azimuth / 0.5 - 0.4, 0, 1);
    dots.uPush.value = motion && pointer ? 1 : 0;
    if (pointer) dots.uPointer.value.set(pointer.x - width / 2, height / 2 - pointer.y);
    else dots.uPointer.value.set(9e3, 9e3);
  }

  // the pieces appear together, once the last of them is on the graphics card
  #fadeIn({ seconds, motion }: Frame): void {
    const all = !this.#loading && this.#office.every((points) => this.#sent.has(points.object));
    if (!all) settle(this.#there, 0);
    else if (!motion || seconds === 0) settle(this.#there, 1);
    else pull(this.#there, 1, pace.dimRate, seconds);
    this.#shaders.dots.uThere.value = this.#there.value;
  }

  #show(): void {
    const part = this.#part;
    for (const points of this.#office) points.object.visible = part > 0;
    for (const person of this.#people.values()) person.show(part > 0);
    const { glass, cone, line } = this.scene.materials;
    for (const material of [glass, cone, line]) material.visible = part < 1;
    // the soft spots under the figures would be darker than the void
    const spots = this.scene.three.getObjectByName('footShadows') as Mesh<
      BufferGeometry,
      ShaderMaterial
    >;
    if (spots) spots.material.uniforms.fade!.value = 1 - part;
    const screens = this.scene.screens;
    if (screens) screens.back.visible = part > 0.5;
    for (const points of this.#unsent) points.visible = false;
  }

  // drawn once, even while unseen, puts the points on the graphics card
  #send(): void {
    const [next] = this.#unsent;
    if (!next) return;
    this.#unsent.delete(next);
    this.#sent.add(next);
    next.visible = true;
  }

  #clearOffice(): void {
    for (const points of this.#office) points.dispose();
    this.#unsent.clear();
    this.#office = [];
  }
}

export const dotsView = (scene: OfficeScene): DottedView => new Dots(scene);
