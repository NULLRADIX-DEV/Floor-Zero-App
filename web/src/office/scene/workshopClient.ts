import type { FigureLook } from '../state';
import type { Packed } from './packed';
import type { FigureParts, Job, OfficeDots, OfficeParts, Reply, Request } from './workshop';

export type WorkshopWorker = Pick<Worker, 'postMessage' | 'terminate' | 'onmessage' | 'onerror'>;

interface Waiting {
  resolve: (result: never) => void;
  reject: (error: Error) => void;
}

const startWorker = (): WorkshopWorker =>
  new Worker(new URL('./workshop.worker.ts', import.meta.url), { type: 'module' });

export class Workshop {
  #worker: WorkshopWorker;
  #waiting = new Map<number, Waiting>();
  #asked = 0;
  #gone: Error | null = null;
  #solid = 0; // office and figure jobs not answered yet
  #held: (() => Promise<void>)[] = []; // points, one job at a time once nothing solid waits
  #officeDots: Promise<OfficeDots> | null = null; // held, not sent yet
  #dotting = false;
  #resting = false;
  #broke!: () => void;
  // the worker died, not asked to
  readonly failed = new Promise<void>((done) => (this.#broke = done));

  constructor(worker: WorkshopWorker = startWorker()) {
    this.#worker = worker;
    this.#worker.onmessage = ({ data }: MessageEvent<Reply>) => {
      const waiting = this.#waiting.get(data.id);
      this.#waiting.delete(data.id);
      if ('error' in data) waiting?.reject(new Error(data.error));
      else waiting?.resolve(data.result as never);
    };
    this.#worker.onerror = (event) => {
      this.#end(event.message || 'the workshop failed to start');
      this.#broke();
    };
  }

  office(): Promise<OfficeParts> {
    return this.#askSolid({ type: 'office' });
  }

  // whoever asks before it is sent gets the same answer
  dots(): Promise<OfficeDots> {
    return (this.#officeDots ??= this.#hold<OfficeDots>(
      { type: 'dots' },
      () => (this.#officeDots = null),
    ));
  }

  figure(look: FigureLook, seedKey: string): Promise<FigureParts> {
    return this.#askSolid({ type: 'figure', look, seedKey });
  }

  // the points of a figure that figure() has built
  figureDots(seedKey: string): Promise<Packed> {
    return this.#hold({ type: 'figureDots', seedKey });
  }

  // no next figure is sent to the worker while the office rests
  rest(resting: boolean): void {
    this.#resting = resting;
    this.#release();
  }

  close(): void {
    this.#end('the workshop is closed');
  }

  #askSolid<T>(job: Job): Promise<T> {
    this.#solid += 1;
    return this.#ask<T>(job).finally(() => {
      this.#solid -= 1;
      this.#release();
    });
  }

  #hold<T>(job: Job, sent?: () => void): Promise<T> {
    return new Promise<T>((resolve, reject) => {
      this.#held.push(() => {
        sent?.();
        return this.#ask<T>(job).then(resolve, reject);
      });
      // figures asked for in the same turn still go first
      queueMicrotask(() => this.#release());
    });
  }

  #release(): void {
    if (this.#resting || this.#solid > 0 || this.#dotting) return;
    const next = this.#held.shift();
    if (!next) return;
    this.#dotting = true;
    void next().finally(() => {
      this.#dotting = false;
      this.#release();
    });
  }

  #ask<T>(job: Job): Promise<T> {
    return new Promise<T>((resolve, reject) => {
      if (this.#gone) return reject(this.#gone);
      const id = (this.#asked += 1);
      this.#waiting.set(id, { resolve, reject });
      this.#worker.postMessage({ id, job } satisfies Request);
    });
  }

  #end(reason: string): void {
    this.#gone = new Error(reason);
    this.#worker.terminate();
    for (const { reject } of this.#waiting.values()) reject(this.#gone);
    this.#waiting.clear();
    // asked of a workshop that is gone, they reject
    for (const job of this.#held.splice(0)) void job();
  }
}
