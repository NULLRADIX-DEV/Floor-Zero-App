import { pieces, type Piece, type PieceKind } from '../floor/pieces';
import { pieceKey, randomOf } from '../random';
import type { FigureLook } from '../state';
import { Kit, type Part, type PieceBuilder } from './kit';
import { buffersOf, type Packed } from './packed';
import { roomLights } from './roomLights';

export interface MovablePart {
  id: string; // id of the seat for chairs
  kind: PieceKind;
  x: number;
  y: number;
  z: number;
  yaw: number;
  part: Part; // drawn around its own origin
}

export interface OfficeParts {
  standing: Part;
  movable: MovablePart[];
  missing: PieceKind[]; // kinds nobody draws yet
}

export type OfficeDots = Readonly<Record<string, Packed>>; // point clouds by name

export interface FigureParts {
  body: Packed;
}

export type Job =
  | { type: 'office' }
  | { type: 'dots' }
  | { type: 'figure'; look: FigureLook; seedKey: string }
  | { type: 'figureDots'; seedKey: string };
export type Request = { id: number; job: Job };
export type Reply = { id: number; result: unknown } | { id: number; error: string };

export interface Makers {
  body?: (look: FigureLook, seedKey: string) => Packed;
  bodyDots?: (body: Packed, seedKey: string) => Packed;
  officeDots?: (office: OfficeParts) => OfficeDots;
}

export type Builders = { [K in PieceKind]?: PieceBuilder<K> };

const movableKinds: ReadonlySet<PieceKind> = new Set(['chair', 'bag']);

export function buildersFrom(modules: Record<string, { default: unknown }>): Builders {
  return Object.fromEntries(
    Object.entries(modules).map(([path, module]) => [
      path.slice(path.lastIndexOf('/') + 1, -'.ts'.length),
      module.default,
    ]),
  ) as Builders;
}

export const installed = (): Builders =>
  buildersFrom(import.meta.glob<{ default: unknown }>('./pieces/*.ts', { eager: true }));

// each maker is found by its file, a missing file is no build error
export function installedMakers(): Makers {
  const body = import.meta.glob<{ buildBody: Makers['body'] }>('../figure/body/body.ts', {
    eager: true,
  });
  const bodyDots = import.meta.glob<{ bodyDots: Makers['bodyDots'] }>('../views/dots/body.ts', {
    eager: true,
  });
  const officeDots = import.meta.glob<{ officeDots: Makers['officeDots'] }>(
    '../views/dots/office.ts',
    { eager: true },
  );
  return {
    body: Object.values(body)[0]?.buildBody,
    bodyDots: Object.values(bodyDots)[0]?.bodyDots,
    officeDots: Object.values(officeDots)[0]?.officeDots,
  };
}

function draw(kit: Kit, piece: Piece, builder: PieceBuilder<PieceKind>): void {
  builder(kit, piece, randomOf(pieceKey(piece.kind, piece.x, piece.z)));
}

function movablePart(piece: Piece, builder: PieceBuilder<PieceKind>): MovablePart {
  const kit = new Kit();
  draw(kit, piece, builder);
  return {
    id: 'id' in piece ? piece.id : piece.kind,
    kind: piece.kind,
    x: piece.x,
    y: piece.kind === 'bag' ? piece.height : 0,
    z: piece.z,
    yaw: piece.yaw,
    part: kit.finish(),
  };
}

export function furnish(plan: readonly Piece[], builders: Builders): OfficeParts {
  const standing = new Kit();
  const movable: MovablePart[] = [];
  const missing = new Set<PieceKind>();
  for (const piece of plan) {
    const builder = builders[piece.kind] as PieceBuilder<PieceKind> | undefined;
    if (!builder) missing.add(piece.kind);
    else if (movableKinds.has(piece.kind)) movable.push(movablePart(piece, builder));
    else {
      standing.at(placeOf(piece), () => draw(standing, piece, builder));
      standing.closeCones();
    }
  }
  return { standing: standing.finish(), movable, missing: [...missing] };
}

// a piece says where it stands, its height or size is up to the builder
const placeOf = ({ x, z, yaw }: Piece) => ({ x, z, yaw });

function needed<T>(maker: T | undefined, what: string, file: string): T {
  if (!maker) throw new Error(`no ${what} maker yet: ${file} is missing`);
  return maker;
}

export function createWorkshop(builders: Builders, makers: Makers): (job: Job) => unknown {
  let furnished: OfficeParts | null = null;
  const bodies = new Map<string, Packed>();
  // what the dots are made from is copied, the buffers of an answer leave the worker
  return (job) => {
    switch (job.type) {
      case 'office': {
        const office = furnish(pieces, builders);
        office.standing.lights.push(...roomLights);
        furnished = makers.officeDots ? structuredClone(office) : office;
        return office;
      }
      case 'dots': {
        if (!furnished) throw new Error('dots() needs office() first');
        const maker = needed(makers.officeDots, 'office dot', 'views/dots/office.ts');
        const dots = maker(furnished);
        furnished = null;
        return dots;
      }
      case 'figure': {
        const make = needed(makers.body, 'body', 'figure/body/body.ts');
        const body = make(job.look, job.seedKey);
        if (makers.bodyDots) bodies.set(job.seedKey, structuredClone(body));
        return { body } satisfies FigureParts;
      }
      case 'figureDots': {
        const maker = needed(makers.bodyDots, 'body dot', 'views/dots/body.ts');
        const body = bodies.get(job.seedKey);
        if (!body) throw new Error('figureDots() needs figure() first');
        bodies.delete(job.seedKey);
        return maker(body, job.seedKey);
      }
    }
  };
}

interface ReplyPort {
  postMessage(reply: Reply, options?: StructuredSerializeOptions): void;
}

export function respond(port: ReplyPort, perform: (job: Job) => unknown, request: Request): void {
  const { id, job } = request;
  try {
    const result = perform(job);
    port.postMessage({ id, result }, { transfer: buffersOf(result) });
  } catch (error) {
    port.postMessage({ id, error: error instanceof Error ? error.message : String(error) });
  }
}
