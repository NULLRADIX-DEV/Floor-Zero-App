import type { LiveSource } from '../../src/api/source';
import type { LiveBatch, LogLine, LogPageRequest } from '../../src/api/types.gen';
import { sampleCompany } from '../../src/sample/company';

export const logPageSize = 100;

export function logLine(id: number, part: Partial<LogLine> = {}): LogLine {
  return {
    id,
    at: new Date(2026, 0, 15, 13, 0, id % 60).toISOString(),
    personId: null,
    who: 'Du',
    group: 'messages',
    activity: 'talking',
    text: `Zeile ${id}`,
    orderNumber: null,
    ...part,
  };
}

export const logLines = (count: number): LogLine[] =>
  Array.from({ length: count }, (_, index) => logLine(index + 1));

export function pageOf(all: readonly LogLine[], { before, group, personId }: LogPageRequest) {
  const fitting = all
    .filter(
      (line) =>
        (before === null || line.id < before) &&
        (group === null || line.group === group) &&
        (personId === null || line.personId === personId),
    )
    .reverse();
  return { lines: fitting.slice(0, logPageSize), more: fitting.length > logPageSize };
}

export class LogSource implements LiveSource {
  readonly asked: { name: string; request: unknown }[] = [];
  failing = false;
  #lines: LogLine[];
  #batch: ((batch: LiveBatch) => void) | undefined;
  #seq = 1;

  constructor(lines: LogLine[]) {
    this.#lines = lines;
  }

  follow: LiveSource['follow'] = (_epoch, _after, onBatch) => {
    this.#batch = onBatch;
    const { people, host } = sampleCompany().sections;
    const still = host.map((view) => ({ ...view, motion: false }));
    const changes = Object.entries({ people, host: still }).map(([name, items]) => ({
      name,
      items,
      removed: [],
    }));
    queueMicrotask(() => onBatch({ epoch: 'log', seq: 1, fresh: true, changes }));
    return () => {};
  };

  call: LiveSource['call'] = async (name, request) => {
    this.asked.push({ name, request });
    if (this.failing) throw new Error('failing');
    if (name === 'log.page') return pageOf(this.#lines, request as LogPageRequest) as never;
    const { id } = request as { id: number };
    const line = this.#lines.find((one) => one.id === id)!;
    return { line, text: `${line.text}, ganz`, detail: null } as never;
  };

  send(...lines: LogLine[]): void {
    this.#lines.push(...lines);
    const changes = [{ name: 'log', items: lines, removed: [] }];
    this.#batch!({ epoch: 'log', seq: ++this.#seq, fresh: false, changes });
  }
}
