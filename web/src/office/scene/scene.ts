import {
  ACESFilmicToneMapping,
  Color,
  MeshDepthMaterial,
  type Object3D,
  PCFShadowMap,
  Scene,
  WebGLRenderer,
  type Box3,
  type PerspectiveCamera,
  type Vector3,
} from 'three';
import type { FigureMesh } from '../figure/figureMesh';
import { bones } from '../figure/skeleton';
import type { Target } from '../office';
import type { OfficePlan } from '../state';
import type { Company, Figure } from '../sim/shapes';
import { linear } from '../tone';
import type { Frame, OfficeView } from '../views/view';
import { assemble, type Built } from './assemble';
import { Bodies } from './bodies';
import { deskBox, personBox } from './boxes';
import { night, type Daylight } from './effects/daylight';
import { createMaterials, type Materials } from './materials';
import { voidColor } from './ramp';
import { createShared, type Shared } from './shared';
import { Stage } from './stage';
import type { BoardNumbers } from './surfaces/numberBoard';
import type { ScreenMesh } from './surfaces/screenMesh';
import type { OfficeDots } from './workshop';
import type { Workshop } from './workshopClient';

export type MakeView = (scene: OfficeScene) => OfficeView;

const exposure = 1.85;
const secondLoss = 60_000; // milliseconds
const headBone = bones.findIndex((bone) => bone.name === 'head');
const headMiddle = 0.174; // metres above the head bone
const fonts = [
  '640 40px "Roboto Flex Variable"',
  '600 20px "Space Grotesk Variable"',
  '400 14px "Inter Variable"',
];
const noNumbers: BoardNumbers = {
  working: 0,
  waiting: 0,
  archive: 0,
  pause: 0,
  doneToday: 0,
  needsYou: 0,
};

function promise(): { done: Promise<void>; resolve: () => void; reject: (error: unknown) => void } {
  let resolve!: () => void;
  let reject!: (error: unknown) => void;
  const done = new Promise<void>((yes, no) => {
    resolve = yes;
    reject = no;
  });
  // a rebuild may fail while nobody waits for it
  done.catch(() => {});
  return { done, resolve, reject };
}

export class OfficeScene {
  readonly three = new Scene();
  readonly shared: Shared = createShared();
  readonly renderer: WebGLRenderer;
  readonly materials: Materials = createMaterials(this.shared);
  readonly failed: Promise<void>;

  readonly #depth = new MeshDepthMaterial();
  readonly #stage: Stage;
  readonly #bodies: Bodies;
  readonly #fail: () => void;
  #loaded = promise();
  #built: Built | null = null;
  #freeing: (() => void)[] = [];
  #run = 0;
  #asked = false;
  #ready = false;
  #gone = false; // destroyed
  #over = false; // failed, no picture will come again
  #drawn = false; // since the last load
  #lostAt = -Infinity;
  #day: Daylight = night;
  readonly #sky = new Color();
  readonly #ground = new Color();
  #streams = true;
  #figures: readonly Figure[] = [];
  #company: Company | null = null;
  #boards: [OfficePlan | null, BoardNumbers] = [null, noNumbers];
  #ratio = 1;
  #shadows = { every: 1, drawn: 0 };

  constructor(
    canvas: HTMLCanvasElement,
    readonly workshop: Workshop,
  ) {
    const renderer = new WebGLRenderer({
      canvas,
      antialias: true,
      powerPreference: 'high-performance',
    });
    renderer.toneMapping = ACESFilmicToneMapping;
    renderer.toneMappingExposure = exposure;
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = PCFShadowMap;
    this.renderer = renderer;
    this.#stage = new Stage(renderer, this.three);
    this.#bodies = new Bodies(
      workshop,
      this.materials.person,
      this.#depth,
      this.#stage,
      () => this.#loaded.done,
      () => !this.#drawn,
    );
    let fail!: () => void;
    this.failed = new Promise<void>((done) => (fail = done));
    this.#fail = fail;
    canvas.addEventListener('webglcontextlost', this.#lost);
    canvas.addEventListener('webglcontextrestored', this.#restored);
  }

  // resolves when the first full picture can be drawn, again after a lost context
  load(): Promise<void> {
    if (!this.#asked) {
      this.#asked = true;
      void this.#build();
    }
    return this.#loaded.done;
  }

  async loadDots(): Promise<OfficeDots> {
    await this.load();
    const dots = await this.workshop.dots();
    // computed over a lost context, they wait for the pieces they hang on
    await this.load();
    return dots;
  }

  // the back of the screens, only the dotted view shows it
  get screens(): ScreenMesh | null {
    return this.#built?.screens ?? null;
  }

  // who was last asked to stand in the office
  get figures(): readonly Figure[] {
    return this.#figures;
  }

  figureMesh(id: string): FigureMesh | null {
    return this.#bodies.get(id);
  }

  // loading takes its frames only while the office does not rest
  rest(resting: boolean): void {
    this.#stage.rest(resting);
  }

  people(figures: readonly Figure[]): void {
    this.#figures = figures;
    this.#bodies.want(figures);
  }

  // joins the parent once its shaders are built, false when the context was lost
  prepare(object: Object3D, parent: Object3D): Promise<boolean> {
    return this.#stage.bring(() => [object], parent, false);
  }

  // resolves when every body asked for stands, needs load()
  arrived(): Promise<void> {
    return this.#bodies.arrived();
  }

  boards(plan: OfficePlan | null, numbers: BoardNumbers): void {
    this.#boards = [plan, numbers];
    this.#built?.boards.show(plan, numbers);
  }

  daylight(day: Daylight): void {
    this.#day = day;
    const tone = linear(day.sky);
    this.#sky.setRGB(tone, tone, tone * 1.083);
    this.#built?.sun.set(day);
    this.#built?.city.daylight(day);
  }

  send(from: string, to: string): void {
    this.#built?.streams.send(from, to);
  }

  // whom a message reached in the last step
  landed(): readonly string[] {
    return this.#built?.streams.landed() ?? [];
  }

  streams(on: boolean): void {
    this.#streams = on;
    this.#built?.streams.show(on);
  }

  // the memory tree lights up
  glow(): void {
    this.#built?.memory.glow();
  }

  step(frame: Frame): void {
    this.#company = frame.company;
    const built = this.#built;
    if (!built || !this.#ready) return;
    const { shared } = this;
    shared.time.value = frame.time;
    shared.zoom.value = frame.zoom;
    shared.pixels.value = (frame.height * this.#ratio) / (2 * frame.lens.spread);
    const jump = !frame.motion || frame.seconds === 0;
    // one picture after a jump must not keep old shadows
    if (jump) this.#shadows.drawn = 0;
    built.lamps.step(frame.company.active, frame.seconds, jump);
    built.movers.step(frame);
    this.#bodies.place(frame.company.figures);
    for (const effect of built.effects) effect.step(frame);
  }

  draw(camera: PerspectiveCamera): void {
    if (!this.#ready) return;
    const shadows = this.#shadows;
    const { shadowMap } = this.renderer;
    shadowMap.autoUpdate = shadows.every === 1;
    if (shadows.every > 1 && shadows.drawn++ % shadows.every === 0) shadowMap.needsUpdate = true;
    // the dotted view stands in the void, whatever the time of day
    this.three.background = this.#ground.copy(this.#sky).lerp(voidColor, this.shared.dots.value);
    this.renderer.render(this.three, camera);
    this.#drawn = true;
  }

  size(width: number, height: number, ratio: number): void {
    this.#ratio = ratio;
    this.renderer.setDrawingBufferSize(width, height, ratio);
  }

  // the shadow map follows every n-th frame
  shadows(every: number): void {
    this.#shadows = { every, drawn: 0 };
  }

  // a person from head to feet, or the top of a desk by the desk's id
  place({ kind, id }: Target): Box3 | null {
    if (kind === 'desk') return deskBox(id);
    const figure = this.#company?.figure(id);
    return figure && this.figureMesh(id) ? personBox(figure) : null;
  }

  destroy(): void {
    if (this.#gone) return;
    this.#gone = true;
    const canvas = this.renderer.domElement;
    canvas.removeEventListener('webglcontextlost', this.#lost);
    canvas.removeEventListener('webglcontextrestored', this.#restored);
    this.#unload();
    this.#bodies.dispose();
    this.renderer.dispose();
    this.renderer.forceContextLoss();
  }

  #lost = (): void => {
    const now = performance.now();
    const again = now - this.#lostAt < secondLoss;
    this.#lostAt = now;
    // who still waits for the first picture waits on
    if (this.#ready) this.#loaded = promise();
    this.#unload();
    if (again) this.#giveUp();
  };

  #giveUp(): void {
    this.#over = true;
    this.#fail();
  }

  #restored = (): void => {
    if (!this.#gone && !this.#over && this.#asked) void this.#build();
  };

  async #build(): Promise<void> {
    const run = this.#run;
    const loaded = this.#loaded;
    try {
      if (await this.#furnish(() => run === this.#run)) loaded.resolve();
    } catch (error) {
      if (run !== this.#run) return;
      loaded.reject(error);
      if (this.#lostAt > -Infinity) this.#giveUp();
    }
  }

  async #furnish(current: () => boolean): Promise<boolean> {
    const [office] = await Promise.all([
      this.workshop.office(),
      // a font that does not load costs only its letters
      Promise.allSettled(fonts.map((font) => document.fonts.load(font))),
    ]);
    if (!current()) return false;
    const built = await assemble(office, {
      scene: this.three,
      shared: this.shared,
      materials: this.materials,
      depth: this.#depth,
      stage: this.#stage,
      bodies: this.#bodies.object,
      day: this.#day,
      boards: this.#boards,
      free: (...steps) => this.#freeing.push(...steps),
      current,
    });
    if (!built) return false;
    this.#built = built;
    this.#ready = true;
    this.#shadows.drawn = 0;
    this.daylight(this.#day);
    built.streams.aim((id, out) => this.#head(id, out));
    built.streams.show(this.#streams);
    built.boards.show(...this.#boards);
    this.#bodies.want(this.#figures);
    return true;
  }

  // the head as the body holds it in this frame
  #head(id: string, out: Vector3): boolean {
    const bone = this.figureMesh(id)?.bones[headBone];
    if (!bone) return false;
    bone.updateWorldMatrix(true, false);
    out.set(0, headMiddle, 0).applyMatrix4(bone.matrixWorld);
    return true;
  }

  #unload(): void {
    this.#run += 1;
    this.#ready = false;
    this.#drawn = false;
    this.#built = null;
    this.#stage.cancel();
    this.#bodies.clear();
    for (const step of this.#freeing.splice(0)) step();
    this.three.clear();
    for (const material of Object.values(this.materials)) material.dispose();
    this.#depth.dispose();
  }
}
