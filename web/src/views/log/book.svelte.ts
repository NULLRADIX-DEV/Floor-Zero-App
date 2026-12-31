import { SvelteMap, SvelteSet } from 'svelte/reactivity';
import type { LiveSource } from '../../api/source';
import type { LogEntryView, LogLine, LogPageRequest } from '../../api/types.gen';

export const mostLines = 2000;

export type LogFilter = Omit<LogPageRequest, 'before'>;
export type FullText = Pick<LogEntryView, 'text' | 'detail'> | 'loading' | 'failed';

export const allLines: LogFilter = { group: null, personId: null, team: null, details: false };

type TeamOf = (personId: string | null) => string | undefined;

// newest first, a line that comes again replaces its old self
function merge(one: readonly LogLine[], other: readonly LogLine[]): LogLine[] {
  const byId = new Map([...one, ...other].map((line) => [line.id, line]));
  return [...byId.values()].sort((first, second) => second.id - first.id);
}

export class LogBook {
  filter = $state.raw(allLines);
  lines = $state.raw<readonly LogLine[]>([]);
  more = $state(false);
  loading = $state(false);
  failed = $state(false);
  // new lines that arrived while somebody read further down
  waiting = $state(0);
  atTop = true;
  readonly arrived = new Set<number>();
  readonly open = new SvelteSet<number>();
  readonly texts = new SvelteMap<number, FullText>();

  // where the pages that were dropped from the top start again
  #above = $state.raw<readonly number[]>([]);
  #missed = $state(false);
  #turn = 0;
  #again: () => Promise<void> = () => this.reload();
  #call: LiveSource['call'];
  #teamOf: TeamOf;

  constructor(call: LiveSource['call'], teamOf: TeamOf) {
    this.#call = call;
    this.#teamOf = teamOf;
  }

  get filtered(): boolean {
    const { group, personId, team } = this.filter;
    return group !== null || personId !== null || team !== null;
  }

  get hasNewer(): boolean {
    return this.#above.length > 0;
  }

  // lines are missing at the top, only a new start brings them
  get stale(): boolean {
    return this.#missed && !this.hasNewer;
  }

  filterBy(part: Partial<LogFilter>): Promise<void> {
    this.filter = { ...this.filter, ...part };
    return this.reload();
  }

  reload(): Promise<void> {
    this.#turn++;
    this.lines = [];
    this.#above = [];
    this.#missed = false;
    this.more = false;
    this.loading = false;
    this.failed = false;
    this.waiting = 0;
    return this.#load(null, ({ lines, more }) => {
      this.lines = merge(this.lines, lines);
      this.more = more;
    });
  }

  older(): Promise<void> {
    const last = this.lines.at(-1);
    if (!this.more || !last) return Promise.resolve();
    return this.#load(last.id, ({ lines, more }) => {
      const merged = merge(this.lines, lines);
      this.more = more;
      if (merged.length <= mostLines) return void (this.lines = merged);
      this.#above = [...this.#above, merged[0]!.id];
      this.lines = merged.slice(lines.length);
    });
  }

  newer(): Promise<void> {
    const from = this.#above.at(-1);
    if (from === undefined) return Promise.resolve();
    return this.#load(from + 1, ({ lines }) => {
      const merged = merge(this.lines, lines);
      this.#above = this.#above.slice(0, -1);
      this.more ||= merged.length > mostLines;
      this.lines = merged.slice(0, mostLines);
    });
  }

  retry(): Promise<void> {
    this.failed = false;
    return this.#again();
  }

  take(incoming: readonly LogLine[]): void {
    const known = new Set(this.lines.map((line) => line.id));
    const fitting = incoming.filter((line) => this.#fits(line));
    const added = fitting.filter((line) => !known.has(line.id));
    if (!this.atTop) this.waiting += added.length;
    if (this.hasNewer || this.#missed) {
      this.#missed ||= added.length > 0;
      return;
    }
    if (this.atTop) for (const line of added) this.arrived.add(line.id);
    const merged = merge(this.lines, fitting);
    this.more ||= merged.length > mostLines;
    this.lines = merged.slice(0, mostLines);
  }

  async toggle(id: number): Promise<void> {
    if (this.open.delete(id)) return;
    this.open.add(id);
    await this.read(id);
  }

  async read(id: number): Promise<void> {
    const known = this.texts.get(id);
    if (known && known !== 'failed') return;
    this.texts.set(id, 'loading');
    try {
      this.texts.set(id, await this.#call('log.entry', { id }));
    } catch {
      this.texts.set(id, 'failed');
    }
  }

  #fits({ group, personId }: LogLine): boolean {
    const wanted = this.filter;
    return (
      (wanted.group === null || group === wanted.group) &&
      (wanted.personId === null || personId === wanted.personId) &&
      (wanted.team === null || this.#teamOf(personId) === wanted.team) &&
      (wanted.details || wanted.group === 'details' || group !== 'details')
    );
  }

  async #load(
    before: number | null,
    keep: (page: { lines: readonly LogLine[]; more: boolean }) => void,
  ): Promise<void> {
    if (this.loading) return;
    const turn = this.#turn;
    this.loading = true;
    this.#again = () => this.#load(before, keep);
    try {
      const page = await this.#call('log.page', { before, ...this.filter });
      if (turn === this.#turn) keep(page);
    } catch {
      if (turn === this.#turn) this.failed = true;
    }
    if (turn === this.#turn) this.loading = false;
  }
}
