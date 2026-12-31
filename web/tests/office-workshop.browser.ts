import { afterEach, describe, expect, it, vi } from 'vitest';
import { pieces, type Piece } from '../src/office/floor/pieces';
import type { PieceBuilder } from '../src/office/scene/kit';
import { buffersOf, pack, unpack } from '../src/office/scene/packed';
import { roomLights } from '../src/office/scene/roomLights';
import {
  buildersFrom,
  createWorkshop,
  furnish,
  installed,
  respond,
  type FigureParts,
  type OfficeParts,
  type Reply,
  type Request,
} from '../src/office/scene/workshop';
import { Workshop } from '../src/office/scene/workshopClient';
import { loadFonts } from '../src/office/scene/workshopFonts';
import { pieceKey, randomOf } from '../src/office/random';
import type { FigureLook } from '../src/office/state';
import { BoxGeometry } from 'three';

const look: FigureLook = {
  hair: 'short',
  hairTone: 0.2,
  skin: 0.7,
  cloth: 0.3,
  width: 1,
  top: 'shirt',
  extra: 'none',
};

const block: PieceBuilder<'chair'> = (kit, piece) => {
  kit.box(0, 0, 0, 0.5, 0.5, 0.5, piece.tone);
};

const only = (...kinds: Piece['kind'][]) => pieces.filter((piece) => kinds.includes(piece.kind));

let workshop: Workshop | null = null;
afterEach(() => {
  workshop?.close();
  vi.restoreAllMocks();
});
const open = () => (workshop = new Workshop());

// stands in for the worker and remembers what it is asked
function silentWorker() {
  const sent: Request[] = [];
  return {
    sent,
    stopped: false,
    onmessage: null as Worker['onmessage'],
    onerror: null as Worker['onerror'],
    postMessage(request: Request) {
      sent.push(request);
    },
    terminate() {
      this.stopped = true;
    },
    answer(index: number) {
      const data: Reply = { id: sent[index]!.id, result: {} };
      this.onmessage?.call(this as never, new MessageEvent('message', { data }));
    },
  };
}

const jobs = (worker: ReturnType<typeof silentWorker>) =>
  worker.sent.map(({ job }) => ('seedKey' in job ? `${job.type} ${job.seedKey}` : job.type));

const settled = () => new Promise((done) => requestAnimationFrame(done));

describe('workshop', () => {
  // only the own calls are timed, they never yield, so other test files cannot add to them
  it('page_stays_free_while_the_worker_builds', async () => {
    let sent = 0;
    let arrived = 0;
    const post = Worker.prototype.postMessage;
    vi.spyOn(Worker.prototype, 'postMessage').mockImplementation(function (this: Worker, message) {
      post.call(this, message);
      sent ||= performance.now();
    });
    const start = performance.now();
    const url = new URL('../src/office/scene/workshop.worker.ts', import.meta.url);
    const worker = new Worker(url, { type: 'module' });
    // listens before the client does, so it sees the answer arrive
    worker.addEventListener('message', () => (arrived ||= performance.now()));
    workshop = new Workshop(worker);
    await workshop.office();
    const done = performance.now();
    expect(sent - start).toBeGreaterThan(0);
    expect(sent - start).toBeLessThanOrEqual(50);
    expect(arrived).toBeGreaterThan(sent);
    expect(done - arrived).toBeLessThanOrEqual(50);
  });

  it('missing_kind_is_named_not_fatal', () => {
    const office = furnish(only('plant', 'rack'), { plant: installed().plant });
    expect(office.missing).toEqual(['rack']);
    expect(office.standing.meshes.length).toBeGreaterThan(0);
  });

  it('builders_are_named_after_their_file', () => {
    const modules = { './pieces/chair.ts': { default: block } };
    expect(buildersFrom(modules)).toEqual({ chair: block });
  });

  it('movable_pieces_come_one_by_one', () => {
    const chairs = only('chair').slice(0, 2);
    const office = furnish(chairs, { chair: block });
    expect(office.standing.meshes).toEqual([]);
    expect(office.movable.map((one) => one.id)).toEqual(
      chairs.map((piece) => (piece as { id: string }).id),
    );
    const [first] = office.movable;
    expect([first!.x, first!.y, first!.z, first!.yaw]).toEqual([
      chairs[0]!.x,
      0,
      chairs[0]!.z,
      chairs[0]!.yaw,
    ]);
    const geometry = unpack(first!.part.meshes[0]!.geometry);
    geometry.computeBoundingBox();
    expect(geometry.boundingBox!.min.x).toBeCloseTo(-0.25);
    expect(geometry.boundingBox!.max.x).toBeCloseTo(0.25);
  });

  it('sample_builders_stand_where_the_floor_says', () => {
    for (const piece of only('plant', 'roundTable')) {
      const office = furnish([piece], installed());
      expect(office.missing).toEqual([]);
      const geometry = unpack(office.standing.meshes[0]!.geometry);
      geometry.computeBoundingSphere();
      const { center } = geometry.boundingSphere!;
      expect(Math.hypot(center.x - piece.x, center.z - piece.z)).toBeLessThan(0.6);
    }
  });

  it('figure_answers_with_the_body_alone', () => {
    const made = vi.fn(() => pack(new BoxGeometry()));
    const without = createWorkshop({}, {});
    expect(() => without({ type: 'figure', look, seedKey: '5' })).toThrow('figure/body/body.ts');
    const run = createWorkshop({}, { body: made, bodyDots: made });
    expect(Object.keys(run({ type: 'figure', look, seedKey: '5' }) as FigureParts)).toEqual([
      'body',
    ]);
    expect(made).toHaveBeenCalledTimes(1);
  });

  it('figure_dots_are_a_job_of_their_own', () => {
    const body = () => pack(new BoxGeometry());
    const without = createWorkshop({}, { body });
    without({ type: 'figure', look, seedKey: '5' });
    expect(() => without({ type: 'figureDots', seedKey: '5' })).toThrow('views/dots/body.ts');
    const bodyDots = vi.fn((built) => built);
    const run = createWorkshop({}, { body, bodyDots });
    expect(() => run({ type: 'figureDots', seedKey: '5' })).toThrow('figure() first');
    const { body: answered } = run({ type: 'figure', look, seedKey: '5' }) as FigureParts;
    structuredClone(answered, { transfer: buffersOf(answered) });
    const dots = run({ type: 'figureDots', seedKey: '5' }) as FigureParts['body'];
    expect(dots.attributes[0]!.array.length).toBeGreaterThan(0);
    expect(() => run({ type: 'figureDots', seedKey: '5' })).toThrow('figure() first');
  });

  it('figure_dots_wait_for_everything_solid', async () => {
    const worker = silentWorker();
    workshop = new Workshop(worker);
    void workshop.office();
    void workshop.figure(look, 'a');
    void workshop.figureDots('a').catch(() => {});
    void workshop.figureDots('b').catch(() => {});
    void workshop.figure(look, 'b');
    expect(jobs(worker)).toEqual(['office', 'figure a', 'figure b']);
    worker.answer(0);
    worker.answer(1);
    await settled();
    expect(jobs(worker)).toHaveLength(3);
    worker.answer(2);
    await settled();
    expect(jobs(worker).slice(3)).toEqual(['figureDots a']);
    worker.answer(3);
    await settled();
    expect(jobs(worker).slice(3)).toEqual(['figureDots a', 'figureDots b']);
  });

  it('the_points_of_the_office_wait_for_the_figures', async () => {
    const worker = silentWorker();
    workshop = new Workshop(worker);
    const office = workshop.office();
    worker.answer(0);
    await office;
    const first = workshop.dots();
    const second = workshop.dots();
    void workshop.figure(look, '1');
    await Promise.resolve();
    expect(worker.sent.map(({ job }) => job.type)).toEqual(['office', 'figure']);
    worker.answer(1);
    await expect.poll(() => worker.sent.length).toBe(3);
    expect(worker.sent[2]!.job.type).toBe('dots');
    worker.answer(2);
    await expect(first).resolves.toBe(await second);
  });

  it('held_points_of_the_office_reject_when_closed', async () => {
    workshop = new Workshop(silentWorker());
    const held = workshop.dots();
    workshop.close();
    await expect(held).rejects.toThrow('closed');
  });

  it('held_figure_dots_reject_when_closed', async () => {
    const worker = silentWorker();
    workshop = new Workshop(worker);
    const solid = workshop.figure(look, 'a');
    const held = [workshop.figureDots('a'), workshop.figureDots('b')];
    workshop.close();
    for (const waiting of [solid, ...held]) await expect(waiting).rejects.toThrow('closed');
    expect(worker.stopped).toBe(true);
  });

  it('a_worker_that_does_not_start_is_told', async () => {
    const broken = new Worker('/no-such-worker.js', { type: 'module' });
    workshop = new Workshop(broken);
    await expect(workshop.office()).rejects.toThrow();
  });

  it('the_answer_hands_its_buffers_over', async () => {
    const array = new Float32Array([1, 2, 3]);
    const channel = new MessageChannel();
    const arrived = new Promise<Reply>((done) => {
      channel.port2.onmessage = ({ data }) => done(data);
    });
    respond(channel.port1, () => ({ array }), { id: 7, job: { type: 'office' } });
    expect(array.byteLength).toBe(0);
    expect(await arrived).toEqual({ id: 7, result: { array: new Float32Array([1, 2, 3]) } });
  });

  it('a_failed_job_answers_with_its_text', () => {
    const port = { postMessage: vi.fn() };
    respond(port, createWorkshop({}, {}), { id: 3, job: { type: 'dots' } });
    expect(port.postMessage.mock.calls[0]![0]).toEqual({
      id: 3,
      error: 'dots() needs office() first',
    });
  });

  it('a_font_that_does_not_load_stops_nothing', async () => {
    const fonts = {
      add: () => {
        throw new Error('no font');
      },
    } as unknown as FontFaceSet;
    await expect(loadFonts(fonts)).resolves.toBeUndefined();
  });

  it('office_brings_the_lights_of_the_rooms', () => {
    const { standing } = createWorkshop({}, {})({ type: 'office' }) as OfficeParts;
    expect(standing.lights).toEqual(roomLights);
    expect(roomLights.map((one) => [one.x, one.z, one.radius, one.strength, one.channel])).toEqual([
      [0.8, 4.6, 1.8, 0.4, 'ceiling'],
      [5, 26, 5, 0.3, 'ceiling'],
      [27.6, 27.6, 3.6, 0.68, 'ceiling'],
    ]);
    expect(
      roomLights.map(({ clip }) => [clip!.left, clip!.back, clip!.right, clip!.front]),
    ).toEqual([
      [0, 0, 7, 7],
      [0, 22.4, 11, 30],
      [11, 22.4, 34, 30],
    ]);
    expect(furnish([], {}).standing.lights).toEqual([]);
  });

  it('each_piece_has_its_own_chance', () => {
    const seen: number[] = [];
    const chairs = only('chair').slice(0, 2);
    furnish(chairs, { chair: (_kit, _piece, random) => void seen.push(random()) });
    expect(seen).toEqual(chairs.map(({ kind, x, z }) => randomOf(pieceKey(kind, x, z))()));
  });

  it('standing_piece_is_turned_to_its_place', () => {
    const piece = { kind: 'printer', x: 4, z: 6, yaw: 0.5 } as const;
    const { standing } = furnish([piece], { printer: (kit) => void kit.led(1, 2, 0) });
    expect([...standing.leds]).toEqual([
      expect.closeTo(4 + Math.cos(0.5)),
      2,
      expect.closeTo(6 - Math.sin(0.5)),
    ]);
  });

  it('bag_hangs_at_its_height', () => {
    const office = furnish(only('bag'), { bag: (kit) => void kit.box(0, -1, 0, 0.3, 1, 0.3, 0.5) });
    expect(office.movable[0]!.y).toBe(1.98);
  });

  it('cone_without_light_stays_with_its_piece', () => {
    const pieceAt = (x: number) => ({ kind: 'printer', x, z: 1, yaw: 0 }) as const;
    const { standing } = furnish([pieceAt(1), pieceAt(3)], {
      printer: (kit, piece) => {
        const light = { x: 0, z: 0, radius: 1, strength: 1, channel: 'lamp' } as const;
        kit.light({ ...light, owner: `desk-${piece.x}` });
        if (piece.x === 1) kit.cone(0, 1, 0, 0.1, 0.2, 0.5);
      },
    });
    expect(standing.cones!.spans).toEqual([]);
  });

  it('office_dots_come_from_their_maker', () => {
    const without = createWorkshop({}, {});
    without({ type: 'office' });
    expect(() => without({ type: 'dots' })).toThrow('views/dots/office.ts');
    const officeDots = (office: OfficeParts) => ({
      count: pack(new BoxGeometry(office.standing.meshes.length)),
      seen: office.standing.meshes[0]!.geometry,
    });
    const run = createWorkshop(installed(), { officeDots });
    const answered = run({ type: 'office' });
    structuredClone(answered, { transfer: buffersOf(answered) });
    const dots = run({ type: 'dots' }) as ReturnType<typeof officeDots>;
    expect(dots.seen.attributes[0]!.array.length).toBeGreaterThan(0);
    expect(() => run({ type: 'dots' })).toThrow('office() first');
  });

  it('the_worker_sends_the_office', async () => {
    const office = await open().office();
    expect(office.missing).not.toContain('plant');
    expect(office.standing.meshes.length).toBeGreaterThan(0);
    expect(
      unpack(office.standing.meshes[0]!.geometry).getAttribute('position').count,
    ).toBeGreaterThan(0);
  });

  it('error_in_the_worker_reaches_the_caller', async () => {
    await expect(open().dots()).rejects.toThrow('office() first');
  });

  it('closed_workshop_rejects', async () => {
    const closed = open();
    const waiting = closed.office();
    closed.close();
    await expect(waiting).rejects.toThrow('closed');
  });
});
