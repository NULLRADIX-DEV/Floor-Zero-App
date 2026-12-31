import { expect, test, vi } from 'vitest';
import type { LogLine, LogPageRequest } from '../src/api/types.gen';
import { LogBook, mostLines } from '../src/views/log/book.svelte';
import { held } from './support/held';
import { logLine, logLines, logPageSize, pageOf } from './support/logSource';

const teams: Record<string, string> = { kai: 'Entwicklung', paul: 'Qualität' };

function book(all: LogLine[]) {
  const call = vi.fn(async (_name: string, request: unknown) =>
    pageOf(all, request as LogPageRequest),
  );
  return { call, log: new LogBook(call as never, (id) => teams[id!]) };
}

const ids = (log: LogBook) => log.lines.map((line) => line.id);

test('lines_stay_in_order_of_their_id', async () => {
  const { log } = book(logLines(3));
  await log.reload();

  log.take([logLine(5), logLine(4), logLine(3, { text: 'neu' })]);

  expect(ids(log)).toEqual([5, 4, 3, 2, 1]);
  expect(log.lines[2]!.text).toBe('neu');
});

test('filters_work_together', async () => {
  const { log, call } = book([]);
  await log.filterBy({ group: 'work', personId: 'kai', team: 'Entwicklung' });
  const work = { group: 'work' as const, personId: 'kai' };

  log.take([
    logLine(1, work),
    logLine(2, { ...work, group: 'messages' }),
    logLine(3, { ...work, personId: 'paul' }),
    logLine(4),
  ]);

  expect(ids(log)).toEqual([1]);
  expect(call).toHaveBeenLastCalledWith('log.page', {
    before: null,
    group: 'work',
    personId: 'kai',
    team: 'Entwicklung',
    details: false,
  });
});

test('details_only_show_when_asked_for', async () => {
  const { log } = book([]);
  await log.reload();
  log.take([logLine(1, { group: 'details' })]);
  expect(ids(log)).toEqual([]);

  await log.filterBy({ details: true });
  log.take([logLine(2, { group: 'details' })]);

  expect(ids(log)).toEqual([2]);
});

test('keeps_at_most_two_thousand_lines_and_loads_the_others_again', async () => {
  const { log } = book(logLines(3000));
  await log.reload();

  while (log.more) await log.older();

  expect(log.lines.length).toBeLessThanOrEqual(mostLines);
  expect(ids(log).at(-1)).toBe(1);
  expect(log.hasNewer).toBe(true);

  while (log.hasNewer) await log.newer();

  expect(ids(log)[0]).toBe(3000);
  expect(log.lines.length).toBeLessThanOrEqual(mostLines);
  expect(ids(log)).toEqual(ids(log).map((_, index) => 3000 - index));
  expect(log.more).toBe(true);
});

test('new_lines_leave_no_gap_while_old_ones_are_read', async () => {
  const all = logLines(2500);
  const { log } = book(all);
  await log.reload();
  for (let page = 0; page < 2500 / logPageSize; page += 1) await log.older();
  log.atTop = false;

  log.take([logLine(2501)]);

  expect(log.waiting).toBe(1);
  expect(ids(log)).not.toContain(2501);
});

test('the_answer_of_an_old_filter_does_not_win', async () => {
  type Page = { lines: LogLine[]; more: boolean };
  const pages = [held<Page>(), held<Page>()];
  let asked = 0;
  const log = new LogBook((() => pages[asked++]!.promise) as never, () => undefined);
  const old = log.reload();
  const fresh = log.filterBy({ group: 'work' });

  pages[1]!.give({ lines: [logLine(2)], more: false });
  pages[0]!.give({ lines: [logLine(1)], more: true });
  await Promise.all([old, fresh]);

  expect(ids(log)).toEqual([2]);
  expect(log.more).toBe(false);
});
