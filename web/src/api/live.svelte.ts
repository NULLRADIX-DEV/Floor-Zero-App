import { SvelteMap, SvelteSet } from 'svelte/reactivity';
import { CallProblem } from './call';
import type { LiveSource, StreamEnd } from './source';
import type { LiveBatch, LiveFlows, LiveSections } from './types.gen';

export type LiveStatus = 'connecting' | 'live' | 'lost' | 'closed';

type Item = { id: string | number };
type FlowHandler = (items: readonly never[]) => void;

const sectionNames: Record<keyof LiveSections, true> = {
  accounts: true,
  alarm: true,
  approvals: true,
  chats: true,
  figures: true,
  host: true,
  office: true,
  orders: true,
  people: true,
  plans: true,
  projects: true,
  questions: true,
};
const flowNames: Record<keyof LiveFlows, true> = { chat: true, log: true, moments: true };

const pauses = [0, 1000, 2000, 4000, 8000, 15_000];
const chance = 0.2;
const leastAfterEnd = 1000;
const breakShownAfter = 2000;
const goneAfter = 30_000;
const steadyAfter = 10_000;
const stuck = 'Ein Teil der Anzeige ist stehen geblieben. Lade das Fenster neu.';

export class Live {
  status = $state<LiveStatus>('connecting');
  lostFor = $state(false);
  goneFor = $state(false);
  fresh = $state(0);
  // what the frame shows when a view failed
  problem = $state<string | null>(null);
  label = $state<string | null>(null);

  #source: LiveSource | null = null;
  // made here: a map made inside a reaction is no dependency of it
  #sections = new Map(
    Object.keys(sectionNames).map((name) => [name, new SvelteMap<string, Item>()]),
  );
  #loaded = new SvelteSet<string>();
  #handlers = new Map<string, Set<FlowHandler>>();
  #epoch: string | null = null;
  #seq = 0;
  #attempts = 0;
  #turn = 0;
  #unfollow = () => {};
  #retry: ReturnType<typeof setTimeout> | undefined;
  #breakTimer: ReturnType<typeof setTimeout> | undefined;
  #steadyTimer: ReturnType<typeof setTimeout> | undefined;
  #goneTimer: ReturnType<typeof setTimeout> | undefined;

  // the way in is still being asked for, the frame tells that like a break
  waiting(): void {
    this.#show('lost');
  }

  // a break that began before the source was there counts on
  start(source: LiveSource): void {
    this.#halt();
    this.#source = source;
    this.label = source.label ?? null;
    this.#attempts = 0;
    this.#show('connecting');
    this.#follow();
  }

  stop(): void {
    this.#halt();
    this.#unbroken();
    this.#unsteady();
  }

  #halt(): void {
    this.#turn++;
    this.#unfollow();
    this.#unfollow = () => {};
    clearTimeout(this.#retry);
  }

  close(): void {
    this.stop();
    this.#show('closed');
  }

  section<N extends keyof LiveSections>(name: N): SvelteMap<string, LiveSections[N]> {
    return this.#sections.get(name) as unknown as SvelteMap<string, LiveSections[N]>;
  }

  // false: the host has not read it yet or no longer can, nothing is known, also not that it is empty
  isLoaded(name: keyof LiveSections): boolean {
    return this.#loaded.has(name);
  }

  onFlow<N extends keyof LiveFlows>(
    name: N,
    handler: (items: readonly LiveFlows[N][]) => void,
  ): () => void {
    const handlers = this.#handlers.get(name) ?? new Set<FlowHandler>();
    this.#handlers.set(name, handlers.add(handler));
    return () => handlers.delete(handler);
  }

  readonly call: LiveSource['call'] = async (name, request) => {
    if (this.status === 'closed') throw new CallProblem('closed');
    if (!this.#source) throw new CallProblem('offline');
    try {
      return await this.#source.call(name, request);
    } catch (error) {
      if (error instanceof CallProblem && error.code === 'closed') this.close();
      throw error;
    }
  };

  #follow(): void {
    const turn = ++this.#turn;
    const current = () => turn === this.#turn;
    this.#unfollow = this.#source!.follow(
      this.#epoch,
      this.#seq,
      (batch) => current() && this.#take(batch),
      (end) => current() && this.#ended(end),
    );
  }

  #ended(end: StreamEnd): void {
    this.#turn++;
    if (end === 'closed') return this.close();
    this.#show('lost');
    const pause =
      pauses[Math.min(this.#attempts++, pauses.length - 1)]! * (1 - Math.random() * chance);
    this.#retry = setTimeout(
      () => this.#follow(),
      end === 'ended' ? Math.max(pause, leastAfterEnd) : pause,
    );
  }

  #show(status: LiveStatus): void {
    this.status = status;
    // the pause starts anew only after a connection has held for a while
    if (status === 'live')
      this.#steadyTimer ??= setTimeout(() => (this.#attempts = 0), steadyAfter);
    else this.#unsteady();
    if (status === 'connecting' || status === 'lost') {
      this.#breakTimer ??= setTimeout(() => (this.lostFor = true), breakShownAfter);
      this.#goneTimer ??= setTimeout(() => (this.goneFor = true), goneAfter);
      return;
    }
    this.#unbroken();
    this.lostFor = false;
    this.goneFor = false;
  }

  #unbroken(): void {
    clearTimeout(this.#breakTimer);
    clearTimeout(this.#goneTimer);
    this.#breakTimer = undefined;
    this.#goneTimer = undefined;
  }

  #unsteady(): void {
    clearTimeout(this.#steadyTimer);
    this.#steadyTimer = undefined;
  }

  // a step of another run or after a missed one would lie on an old state
  #fits({ fresh, epoch, seq, changes }: LiveBatch): boolean {
    if (fresh) return true;
    // an empty one only says that nothing is missing, so it has to name the same number
    const follows = changes.length === 0 ? seq === this.#seq : seq <= this.#seq + 1;
    return epoch === this.#epoch && follows;
  }

  #take(batch: LiveBatch): void {
    if (!this.#fits(batch)) {
      this.#epoch = null;
      this.#seq = 0;
      this.#unfollow();
      return this.#ended('ended');
    }
    this.#show('live');
    if (!batch.fresh && (batch.changes.length === 0 || batch.seq <= this.#seq)) return;
    this.#epoch = batch.epoch;
    this.#seq = batch.seq;
    this.#apply(batch);
  }

  #apply({ fresh, changes }: LiveBatch): void {
    if (fresh) {
      for (const map of this.#sections.values()) map.clear();
      this.#loaded.clear();
      this.problem = null;
    }
    const flows: LiveBatch['changes'][number][] = [];
    for (const change of changes) {
      if (change.name in flowNames) flows.push(change);
      const map = this.#sections.get(change.name);
      if (!map) continue;
      if (change.removed === null) {
        map.clear();
        this.#loaded.delete(change.name);
        continue;
      }
      for (const item of change.items as Item[]) map.set(String(item.id), item);
      for (const key of change.removed) map.delete(key);
      this.#loaded.add(change.name);
    }
    if (fresh) this.fresh++;
    // handlers come last, so one that throws costs nothing else
    for (const { name, items } of flows)
      for (const handler of this.#handlers.get(name) ?? []) this.#hand(handler, items);
  }

  #hand(handler: FlowHandler, items: readonly unknown[]): void {
    try {
      handler(items as never[]);
    } catch (error) {
      this.problem = stuck;
      reportError(error);
    }
  }
}

export const live = new Live();
