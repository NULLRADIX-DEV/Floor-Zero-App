import type { WebGLRenderer } from 'three';
import { pace } from '../motion/pace';
import { OfficeCamera } from './camera/camera';
import { OfficeInput } from './camera/input';
import { OfficeKeys } from './camera/keys';
import { homeOf } from './camera/levels';
import { spreads } from './camera/shots';
import { Feeds } from './feeds';
import { showLabels } from './labels/layer.svelte.js';
import { Labels } from './labels/labels.svelte.js';
import { passThrough } from './labels/passThrough';
import { Loop, type Display, type Steps } from './loop';
import type {
  Edges,
  Gesture,
  MountOffice,
  Office,
  OfficeEvents,
  OfficeKey,
  OfficeStart,
  Place,
  Target,
  ViewId,
} from './office';
import { OfficeScene, type MakeView } from './scene/scene';
import { Workshop } from './scene/workshopClient';
import { Sim } from './sim/sim';
import { Sizing } from './sizing';
import { ceoId, type OfficeMoment, type OfficeState } from './state';
import { canDraw, Surface } from './surface';
import { dotsView } from './views/dots/dots';
import { frameOf } from './views/frame';
import { solidView } from './views/solid/solid';
import { ViewSwitch } from './views/switch';
import type { Frame, OfficeView } from './views/view';
import { pageRect } from './where';

export interface Setup {
  views?: readonly MakeView[]; // the first one shows until another is ready
  display?: Display;
}

// what the bench reaches beyond the office of the frame
export interface OpenOffice extends Office {
  readonly renderer: WebGLRenderer | null;
}

class RunningOffice implements OpenOffice {
  private readonly surface: Surface;
  private readonly workshop: Workshop;
  private readonly scene: OfficeScene;
  private readonly sim: Sim;
  private readonly camera = new OfficeCamera();
  private readonly input: OfficeInput;
  private readonly officeKeys: OfficeKeys;
  private readonly labels: Labels;
  private readonly layer: ReturnType<typeof showLabels>;
  private readonly views: readonly OfficeView[];
  private readonly switcher: ViewSwitch<OfficeView>;
  private readonly sizing: Sizing;
  private readonly feeds: Feeds;
  private readonly listening = new AbortController();
  private loop: Loop | null = null;
  private frame: Frame | null = null;
  private pending: OfficeState | null = null;
  private edges: Edges = { top: 0, right: 0, bottom: 0, left: 0 };
  private hovered: string | null = null;
  private standing = 0; // figures the scene was told of
  private turned = false;
  private moving: boolean;
  private loaded = false;
  private announced = false;
  private paused = false;
  private lostFor: number | null = null; // seconds without a picture
  private broken = false;
  private gone = false;

  constructor(
    host: HTMLElement,
    private readonly events: OfficeEvents,
    private readonly start: OfficeStart,
    private readonly setup: Setup,
    private readonly opened: (() => void)[], // closed in reverse, also when the start fails
  ) {
    this.moving = start.motion;
    this.surface = new Surface(host, () => this.resize());
    opened.push(() => this.surface.destroy());
    const { canvas, names } = this.surface;
    this.workshop = new Workshop();
    opened.push(() => this.workshop.close());
    this.scene = new OfficeScene(canvas, this.workshop);
    opened.push(() => this.scene.destroy());
    this.sim = new Sim({ now: start.now().getTime(), motion: start.motion });
    this.camera.motion(start.motion);
    this.camera.steered = () => events.steered();

    this.input = new OfficeInput(canvas, this.camera, this.sim, {
      picked: events.picked,
      moved: events.moved,
      hovered: (target) => this.hover(target?.id ?? null),
    });
    this.officeKeys = new OfficeKeys(this.camera, this.sim, {
      picked: events.picked,
      moved: events.moved,
      switchView: () => this.switchView(),
    });
    opened.push(() => this.input.destroy());
    this.labels = new Labels({
      person: (id) => events.picked({ kind: 'person', id }),
      room: (room) => {
        this.go({ level: 'room', room });
        events.moved(this.camera.place);
      },
    });
    this.layer = showLabels(names, this.labels);
    opened.push(() => this.layer.destroy(), passThrough(names, canvas));

    this.sizing = new Sizing(this.surface, this.scene, this.camera);
    this.feeds = new Feeds(start.now, this.sim, this.scene, (person) => events.nearby(person));
    this.scene.streams(start.streams);
    this.views = (setup.views ?? [solidView, dotsView]).map((make) => {
      const view = make(this.scene);
      opened.push(() => view.destroy());
      return view;
    });
    this.switcher = new ViewSwitch(this.views);
    this.view(start.view);

    const { signal } = this.listening;
    opened.push(() => this.listening.abort());
    canvas.addEventListener('webglcontextlost', () => this.lose(), { signal });
    window.addEventListener('blur', () => this.officeKeys.release(), { signal });
    canvas.addEventListener('webglcontextrestored', () => void this.rebuilt(), { signal });
    document.addEventListener('visibilitychange', () => this.rest(), { signal });
    this.rest();
    void this.scene.failed.then(() => this.fail());
    void this.workshop.failed.then(() => this.fail());
    void this.begin();
  }

  get keys(): readonly OfficeKey[] {
    return this.officeKeys.list;
  }

  get renderer(): WebGLRenderer {
    return this.scene.renderer;
  }

  update(state: OfficeState): void {
    if (this.loaded && !this.paused) this.apply(state);
    else this.pending = state;
  }

  tell(moment: OfficeMoment): void {
    if (moment.kind === 'message') this.scene.send(moment.from, moment.to);
    else this.sim.feel(moment.person, moment.good);
    this.redraw();
  }

  say(person: string, text: string): void {
    this.sim.say(person, text);
    this.redraw();
  }

  go(place: Place): void {
    this.camera.go(place);
    this.redraw();
  }

  view(id: ViewId): void {
    if (id === this.switcher.wanted) return;
    this.switcher.want(id);
    const { level } = this.camera.place;
    const home = homeOf(id);
    // only the dotted view knows the floor as a place of its own
    if ((level === 'overview' || level === 'floor') && level !== home.level) {
      this.go(home);
      if (this.announced) this.events.moved(this.camera.place);
    }
    this.redraw();
  }

  act(gesture: Gesture): void {
    this.sim.act(gesture);
  }

  streams(on: boolean): void {
    this.scene.streams(on);
    this.redraw();
  }

  motion(on: boolean): void {
    this.moving = on;
    this.sim.setMotion(on);
    this.camera.motion(on);
    this.loop?.motion(on);
  }

  cover(edges: Edges): void {
    this.edges = { ...edges };
    this.camera.cover(edges);
    this.redraw();
  }

  where({ kind, id }: Target): DOMRect | null {
    if (!this.announced || this.paused || this.gone || document.hidden) return null;
    // asked right after a resize, before the next frame
    this.resize();
    const asked = kind === 'desk' ? this.sim.deskOf(id) : id;
    const box = asked === null ? null : this.scene.place({ kind, id: asked });
    if (!box) return null;
    const screen = this.surface.canvas.getBoundingClientRect();
    const rect = pageRect(box, (point) => this.camera.project(point), screen, this.edges);
    return rect && new DOMRect(rect.x, rect.y, rect.width, rect.height);
  }

  pause(resting: boolean): void {
    this.paused = resting;
    this.officeKeys.rest(resting);
    this.input.rest(resting);
    this.rest();
    if (!resting && this.loaded && this.pending) this.apply(this.pending);
    this.loop?.pause(resting);
  }

  destroy(): void {
    if (this.gone) return;
    this.gone = true;
    this.loop?.destroy();
    for (const close of this.opened.splice(0).reverse()) close();
  }

  private async begin(): Promise<void> {
    try {
      await this.scene.load();
    } catch (error) {
      if (this.gone) return;
      console.error(error);
      return this.fail();
    }
    if (this.gone) return;
    this.loaded = true;
    if (this.pending) this.apply(this.pending);
    await this.scene.arrived();
    if (this.gone || this.broken) return;
    this.sizing.fit();
    this.loop = new Loop(this.steps(), this.setup.display);
    this.loop.motion(this.moving);
    if (this.paused) this.loop.pause(true);
  }

  private switchView(): void {
    const id = this.switcher.next as ViewId;
    this.events.viewed(id);
    this.view(id);
  }

  private apply(state: OfficeState): void {
    this.pending = null;
    this.sim.set(state);
    this.feeds.take(state);
    this.labels.update(state);
    this.people();
    this.redraw();
  }

  private people(): void {
    this.standing = this.sim.figures.length;
    this.scene.people(this.sim.figures);
    void this.scene.arrived().then(() => this.redraw());
  }

  private steps(): Steps {
    return {
      settle: () => {
        const now = this.start.now().getTime();
        this.sim.settle(now);
        this.sizing.fit();
        this.camera.settle();
        this.news();
      },
      simulate: (seconds) => {
        if (this.lostFor !== null && (this.lostFor += seconds) > pace.contextWait) this.fail();
        this.officeKeys.step();
        this.sim.step(seconds, this.start.now().getTime());
        this.news();
      },
      camera: (seconds) => {
        if (this.sizing.fit()) this.redraw();
        this.turned = this.switcher.step(seconds, !this.moving);
        const { id, share } = this.switcher.heading;
        if (id in spreads) this.camera.view(id as ViewId, share);
        this.camera.step(seconds, this.sim);
      },
      changed: () =>
        this.turned ||
        this.camera.moved ||
        !this.sim.still() ||
        this.labels.stale ||
        this.views.some((view) => view.news?.()),
      views: (seconds) => {
        const frame = (this.frame = frameOf(this.sim, this.camera, {
          ...this.surface.size,
          seconds,
          motion: this.moving,
          ratio: this.sizing.ratio,
          pointer: this.input.pointer,
          hovered: this.hovered,
        }));
        for (const view of this.views) view.step(frame);
      },
      effects: () => {
        this.scene.step(this.frame!);
        for (const person of this.scene.landed())
          for (const view of this.views) view.burst?.(person);
      },
      draw: () => this.draw(),
      labels: (seconds) => this.name(seconds),
      drawn: (script, interval) => this.sizing.take(script, interval, performance.now()),
    };
  }

  // what may have changed with a step of the simulation
  private news(): void {
    if (this.sim.figures.length !== this.standing) this.people();
    if (this.feeds.update()) this.redraw();
    this.feeds.meet(this.camera.place.level === 'walk');
  }

  private draw(): void {
    this.scene.draw(this.camera.three);
    if (this.announced) return;
    this.announced = true;
    this.events.ready();
    this.events.moved(this.camera.place);
  }

  private name(seconds: number): void {
    const id = this.switcher.shown;
    this.layer.dots(id === 'dots');
    this.labels.step(this.sim, (point) => this.camera.project(point), {
      ...this.surface.size,
      id: id as ViewId,
      place: this.camera.place,
      edges: this.edges,
      hovered: this.hovered === ceoId ? null : this.hovered,
      seconds,
      motion: this.moving,
    });
  }

  // loading and drawing wait while nobody sees it
  private rest(): void {
    const resting = this.paused || document.hidden;
    this.workshop.rest(resting);
    this.scene.rest(resting);
  }

  private hover(id: string | null): void {
    this.hovered = id;
    this.redraw();
  }

  private resize(): void {
    if (!this.sizing.fit()) return;
    this.camera.step(0, this.sim);
    // a new size empties the canvas, it is filled before the browser paints
    if (this.announced) this.scene.draw(this.camera.three);
    this.redraw();
  }

  private redraw(): void {
    this.loop?.redraw();
  }

  // no name floats without its picture
  private lose(): void {
    this.lostFor = 0;
    this.surface.names.style.visibility = 'hidden';
  }

  private async rebuilt(): Promise<void> {
    this.lostFor = null;
    await this.scene.load().catch(() => this.fail());
    this.surface.names.style.visibility = '';
    this.redraw();
  }

  private fail(): void {
    if (this.gone || this.broken) return;
    this.broken = true;
    this.destroy();
    this.events.failed();
  }
}

// the office of a device that cannot draw it
function noOffice(events: OfficeEvents): OpenOffice {
  let gone = false;
  queueMicrotask(() => void (gone || events.failed()));
  const nothing = () => {};
  return {
    keys: [],
    renderer: null,
    update: nothing,
    tell: nothing,
    say: nothing,
    go: nothing,
    view: nothing,
    act: nothing,
    streams: nothing,
    motion: nothing,
    cover: nothing,
    where: () => null,
    pause: nothing,
    destroy: () => void (gone = true),
  };
}

export function openOffice(
  host: HTMLElement,
  events: OfficeEvents,
  start: OfficeStart,
  setup: Setup = {},
): OpenOffice {
  if (!canDraw()) return noOffice(events);
  const opened: (() => void)[] = [];
  try {
    return new RunningOffice(host, events, start, setup, opened);
  } catch (error) {
    console.error(error);
    for (const close of opened.splice(0).reverse()) close();
    return noOffice(events);
  }
}

export const mountOffice: MountOffice = openOffice;
