import { Group, type Material, type Object3D } from 'three';
import type { PoseId } from '../src/office/figure/poseId';
import { poses } from '../src/office/figure/poses';
import { poseSize } from '../src/office/figure/pose';
import { pieces, type PieceKind } from '../src/office/floor/pieces';
import { pieceKey } from '../src/office/random';
import type { ViewId } from '../src/office/office';
import { furnish, installed, type FigureParts } from '../src/office/scene/workshop';
import { Workshop } from '../src/office/scene/workshopClient';
import { loadFonts } from '../src/office/scene/workshopFonts';
import type { Figure } from '../src/office/sim/shapes';
import { ceoLook, ceoStanding, crowd, deskOf, poseSecond, standings } from './crowd';
import { figurePlace, figureStage, pieceStage, type Stage } from './framing';
import { lookup } from './lookup';
import type { Lens } from '../src/office/views/view';
import type { MountedOffice } from './office';
import type { ShotName, Shots } from './shots';
import { boundsOf, meshesOf, Stand } from './stand';
import { flat } from './surfaces';

export interface Measure {
  frame: number;
  script: number;
  calls: number;
  triangles: number;
  points: number;
  megabytes: number;
}

// a stage or lens of the reference wins over the own one, so both cameras stand alike
export interface Bench {
  ready: Promise<void>;
  piece(kind: PieceKind, index: number, view: ViewId, stage?: Stage): Promise<void>;
  figure(role: string, pose: PoseId, view: ViewId, stage?: Stage): Promise<void>;
  surface(name: string): Promise<void>;
  shot(name: ShotName, view: ViewId, lens?: Lens): Promise<void>;
  // times the mounted office, with ?people=8 only the eight of the template
  measure(frames: number, view?: ViewId, place?: string): Promise<Measure>;
}

declare global {
  interface Window {
    bench: Bench;
  }
}

interface FigureMesh {
  readonly object: Object3D;
  place(figure: Figure): void;
  dispose(): void;
}

interface FigureShadows {
  readonly object: Object3D;
  place(figures: readonly Figure[]): void;
  dispose(): void;
}

const figureModules = import.meta.glob<{
  FigureMesh: new (parts: FigureParts, material: Material) => FigureMesh;
}>('../src/office/figure/figureMesh.ts');
const shadowModules = import.meta.glob<{
  FigureShadows: new (most: number) => FigureShadows;
}>('../src/office/figure/figureShadow.ts');

let stand: Stand | null = null;
let shots: Shots | null = null;
let workshop: Workshop | null = null;
let mounted: MountedOffice | null = null;
let figureShown: { dispose(): void }[] = [];

// only what is asked for stands on the page
function present(element: HTMLElement): void {
  document.body.replaceChildren(element);
}

function onStand(): Stand {
  stand ??= new Stand();
  Object.assign(stand.canvas.style, { display: 'block', width: '100vw', height: '100vh' });
  present(stand.canvas);
  return stand;
}

async function piece(kind: PieceKind, index: number, view: ViewId, stage?: Stage): Promise<void> {
  const one = pieces.filter((entry) => entry.kind === kind)[index];
  if (!one) throw new Error(`there is no piece ${kind}:${index}`);
  if (view === 'dots') throw new Error('the dots of one piece are not connected yet');
  // pieces of one kind on one spot share their key, the reference shows them together
  const key = pieceKey(kind, one.x, one.z);
  const together = pieces.filter(
    (entry) => entry.kind === kind && pieceKey(kind, entry.x, entry.z) === key,
  );
  const { standing, movable, missing } = furnish(together, installed());
  if (missing.length) throw new Error(`piece ${kind} needs web/src/office/scene/pieces/${kind}.ts`);
  const alone = onStand();
  const moved = movable[0];
  const part = moved?.part ?? standing;
  const subject = meshesOf(part, alone.materials);
  if (moved) {
    subject.position.set(moved.x, moved.y, moved.z);
    subject.rotation.y = moved.yaw;
  }
  const { min, max } = boundsOf(subject);
  if (part.screens.length) subject.add(alone.screens(part.screens));
  alone.show(subject, stage ?? pieceStage(kind, one.yaw, min, max), part.lights);
}

async function figure(role: string, pose: PoseId, view: ViewId, stage?: Stage): Promise<void> {
  const desk = deskOf(role);
  if (desk === null) throw new Error(`there is no role ${role}`);
  if (!Object.hasOwn(poses, pose)) throw new Error(`there is no pose ${pose}`);
  if (view === 'dots') throw new Error('the dots of a figure are not connected yet');
  const { FigureMesh } = await lookup(figureModules, '../src/office/figure/figureMesh.ts');
  const { FigureShadows } = await lookup(shadowModules, '../src/office/figure/figureShadow.ts');
  const id = role === ceoStanding.id ? ceoStanding.id : String(desk);
  const look = crowd.people.find((person) => person.id === id)?.look ?? ceoLook;
  workshop ??= new Workshop();
  const parts = await workshop.figure(look, id);
  const alone = onStand();
  const body = new FigureMesh(parts, alone.materials.person);
  const shadow = new FigureShadows(1);
  for (const shown of figureShown) shown.dispose();
  figureShown = [body, shadow];
  const values = new Float32Array(poseSize);
  poses[pose](values, poseSecond, (standings[desk] ?? ceoStanding).seed);
  const standing: Figure = {
    id,
    look,
    ...figurePlace,
    y: 0,
    yaw: 0,
    pose: values,
    seated: 0,
    speed: 0,
    spot: null,
    awake: 1,
    hand: false,
    speech: '',
  };
  body.place(standing);
  shadow.place([standing]);
  const subject = new Group();
  subject.add(body.object, shadow.object);
  alone.show(subject, stage ?? figureStage, []);
}

async function surface(name: string): Promise<void> {
  const canvas = flat(name);
  canvas.style.display = 'block';
  present(canvas);
}

async function shot(name: ShotName, view: ViewId, lens?: Lens): Promise<void> {
  const { Shots } = await import('./shots');
  shots ??= new Shots();
  Object.assign(shots.canvas.style, { display: 'block', width: '100vw', height: '100vh' });
  present(shots.canvas);
  await shots.show(name, view, lens);
}

async function measure(
  frames: number,
  view: ViewId = 'solid',
  place = 'overview',
): Promise<Measure> {
  const { MountedOffice } = await import('./office');
  mounted ??= new MountedOffice(Number(new URLSearchParams(location.search).get('people') ?? 30));
  present(mounted.host);
  return mounted.measure(frames, view, place);
}

async function prepare(): Promise<void> {
  document.body.style.margin = '0';
  await loadFonts(document.fonts);
}

window.bench = { ready: prepare(), piece, figure, surface, shot, measure };
