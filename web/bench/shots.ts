import { PerspectiveCamera } from 'three';
import { shotOf, spreads } from '../src/office/camera/shots';
import { poseSize } from '../src/office/figure/pose';
import { poses } from '../src/office/figure/poses';
import { pieces } from '../src/office/floor/pieces';
import { roomAt, roomOf } from '../src/office/floor/rooms';
import type { Room, RoomId } from '../src/office/floor/shapes';
import type { Place, ViewId } from '../src/office/office';
import type { OfficeScene } from '../src/office/scene/scene';
import { Workshop } from '../src/office/scene/workshopClient';
import type { Company, Figure } from '../src/office/sim/shapes';
import type { Frame, Lens, OfficeView } from '../src/office/views/view';
import {
  boardNumbers,
  ceoLook,
  ceoStanding,
  crowd,
  deskOf,
  poseSecond,
  standings,
  walkingCeo,
  type Standing,
} from './crowd';
import { lookup } from './lookup';
import { aim } from './stand';

type SceneModule = {
  OfficeScene: new (canvas: HTMLCanvasElement, workshop: Workshop) => OfficeScene;
};
type ViewModule = Record<string, (scene: OfficeScene) => OfficeView>;

const makers = {
  solid: 'solidView',
  dots: 'dotsView',
} as const;

const sceneModules = import.meta.glob<SceneModule>('../src/office/scene/scene.ts');
const viewModules = import.meta.glob<ViewModule>('../src/office/views/*/{solid,dots}.ts');

type Override = Partial<Omit<Lens, 'spread'>>;

interface Camera {
  place: Place;
  person?: string; // role of who is looked at
  solid?: Override;
  dots?: Override;
}

const room = (id: RoomId, solid?: Override): Camera => ({
  place: { level: 'room', room: id },
  solid,
});
const person = (role: string, solid: Override, dots?: Override): Camera => ({
  place: { level: 'person', person: role },
  person: role,
  solid,
  dots,
});

// the numbers of the approved pictures
const cameras = {
  overview: { place: { level: 'overview' } },
  floor: { place: { level: 'floor' } },
  dev: room('dev'),
  plan: room('plan', { distance: 15, azimuth: 0.35, polar: 1.02 }),
  archive: room('archive', { distance: 15, azimuth: 0.3, polar: 1.05 }),
  pause: room('pause', { x: 21.5, z: 26, distance: 32, azimuth: 0.25, polar: 0.98 }),
  kitchen: room('pause', { x: 15.2, z: 24.2, y: 0.8, distance: 12, azimuth: 0.35, polar: 1.15 }),
  server: room('server', { distance: 14, azimuth: -0.35, polar: 1.05 }),
  ceo: room('ceo', { distance: 15, azimuth: 0.5, polar: 1.02 }),
  lead: room('lead', { distance: 17, azimuth: 0.3, polar: 1 }),
  media: room('media'),
  sofa: room('pause', { x: 28.8, z: 26.6, y: 0.6, distance: 15, azimuth: -0.5, polar: 1.05 }),
  person: person('allrounder', { distance: 5.2 }),
  face: person('logic-reviewer', { distance: 2.6, y: 1.1, polar: 1.4 }, { distance: 3.6 }),
  walk: { place: { level: 'walk' }, solid: { azimuth: 0.5 } },
  change: { place: { level: 'floor' } },
} satisfies Record<string, Camera>;

export type ShotName = keyof typeof cameras;

function figureOf({ id, activity, pose, seed, x, y, z, yaw, seated }: Standing): Figure {
  const values = new Float32Array(poseSize);
  poses[pose](values, poseSecond, seed);
  const look = crowd.people.find((one) => one.id === id)?.look ?? ceoLook;
  const awake = id !== ceoStanding.id && (activity === 'free' || activity === 'waiting') ? 0.62 : 1;
  const rest = { speed: 0, spot: null, hand: false, speech: '' };
  return { id, look, x, y, z, yaw, pose: values, seated, awake, ...rest };
}

function companyOf(ceo: Standing): Company {
  const figures = [...standings, ceo].map(figureOf);
  const atDesk = standings.filter(({ activity }) =>
    ['writing', 'thinking', 'waiting'].includes(activity),
  );
  return {
    figures,
    chairs: pieces.filter((piece) => piece.kind === 'chair'),
    active: new Set([...atDesk.map((one) => one.desk), ceoStanding.desk]),
    figure: (id) => figures.find((one) => one.id === id) ?? null,
    counts: () => boardNumbers,
  };
}

function lensOf(camera: Camera, view: ViewId, company: Company): [Lens, Room | null] {
  const { place } = camera;
  const role = place.level === 'walk' ? ceoStanding.id : camera.person;
  const desk = role === undefined ? null : deskOf(role);
  const id = role === ceoStanding.id ? ceoStanding.id : String(desk);
  const figure = company.figure(id);
  let at = place.level === 'room' ? roomOf(place.room as RoomId) : null;
  if (place.level === 'person' && figure) at = roomAt(figure.x, figure.z);
  const free = {
    width: innerWidth,
    height: innerHeight,
    edges: { top: 0, right: 0, bottom: 0, left: 0 },
  };
  const lens = shotOf(view, place, free, { room: at, figure });
  const own = camera[view];
  const distance = own?.distance && (own.distance * spreads.solid) / lens.spread;
  return [{ ...lens, ...own, distance: distance ?? lens.distance }, at];
}

async function viewOf(id: ViewId, scene: OfficeScene): Promise<OfficeView> {
  const path = `../src/office/views/${id}/${id}.ts`;
  const module = await lookup(viewModules, path);
  return module[makers[id]]!(scene);
}

// the whole office around a fixed company instead of the simulation
export class Shots {
  readonly canvas = document.createElement('canvas');
  #scene: OfficeScene | null = null;
  #views = new Map<ViewId, OfficeView>();

  // a lens of the reference wins: the app may stand further off than the approved pictures
  async show(name: ShotName, view: ViewId, approved?: Lens): Promise<void> {
    const camera: Camera | undefined = cameras[name];
    if (!camera) throw new Error(`there is no shot ${name}`);
    const scene = await this.#office();
    const company = companyOf(name === 'walk' ? walkingCeo : ceoStanding);
    // half way between the two views in the picture of the change
    const change = name === 'change';
    const shown: ViewId[] = change ? ['solid', 'dots'] : [view];
    const [own, at] = lensOf(camera, change ? 'dots' : view, company);
    const lens = approved ?? own;
    const eye = new PerspectiveCamera();
    aim(eye, lens);
    const frame: Frame = {
      company,
      lens,
      time: poseSecond,
      seconds: 0,
      // no time passes: nothing swings, everything stands where it belongs
      motion: true,
      width: innerWidth,
      height: innerHeight,
      ratio: 1,
      zoom: innerHeight / (2 * lens.spread * lens.distance),
      pointer: null,
      room: at,
      hovered: null,
    };
    scene.size(innerWidth, innerHeight, 1);
    scene.people(company.figures);
    scene.boards(crowd.plan, boardNumbers);
    await scene.arrived();
    for (const id of shown) await this.#view(id, scene);
    for (const [id, one] of this.#views) one.share(!shown.includes(id) ? 0 : change ? 0.5 : 1);
    scene.step(frame);
    for (const one of this.#views.values()) one.step(frame);
    scene.draw(eye);
  }

  async #office(): Promise<OfficeScene> {
    if (this.#scene) return this.#scene;
    const { OfficeScene } = await lookup(sceneModules, '../src/office/scene/scene.ts');
    const scene = new OfficeScene(this.canvas, new Workshop());
    await scene.load();
    this.#scene = scene;
    return scene;
  }

  async #view(id: ViewId, scene: OfficeScene): Promise<void> {
    if (this.#views.has(id)) return;
    const view = await viewOf(id, scene);
    await view.ready;
    this.#views.set(id, view);
  }
}
