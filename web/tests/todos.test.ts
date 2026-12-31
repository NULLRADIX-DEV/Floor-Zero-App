import { expect, test } from 'vitest';
import { usd } from '../src/parts/usd';
import { sortTodos } from '../src/views/todos/todos';
import { todoCompany } from './support/todoCompany';

function sources(change: Partial<ReturnType<typeof todoCompany>['sections']> = {}) {
  const sections = { ...todoCompany().sections, ...change };
  return {
    section: (name: keyof typeof sections) =>
      new Map((sections[name] as { id: string }[]).map((item) => [item.id, item])),
  } as unknown as Parameters<typeof sortTodos>[0];
}

const titles = (list: readonly { title: string }[]) => list.map(({ title }) => title);
const { orders, questions } = todoCompany().sections;

test('what_needs_you_stands_first', () => {
  const later = { ...questions[0]!, id: 'later', text: 'Spät', askedAt: '2026-01-15T23:00:00Z' };
  const calm = { ...questions[0]!, id: 'calm', text: 'Ruhig', blocking: false };
  const lonely = { ...orders[2]!, id: 'lonely', title: 'Allein', chatId: 'x' };

  const { needsYou } = sortTodos(
    sources({ orders: [...orders, lonely], questions: [calm, later, questions[0]!] }),
  );

  expect(titles(needsYou).slice(0, 2)).toEqual([questions[0]!.text, 'Spät']);
  expect(titles(needsYou)).toEqual(
    expect.arrayContaining(['Ruhig', 'Allein', 'Anleitung neu gliedern']),
  );
  // order 3 is covered by its open question
  expect(titles(needsYou)).not.toContain('Alte Dateien aufräumen');
  expect(needsYou.map(({ since }) => since).slice(2)).toEqual(
    needsYou
      .map(({ since }) => since)
      .slice(2)
      .sort(),
  );
});

test('every_parked_order_names_its_reason', () => {
  const parked = sortTodos(sources()).running.filter(({ state }) => state === 'Geparkt');

  expect(parked.map(({ reason }) => reason).sort()).toEqual([
    'Das Konto ist voll, weiter um 16:00',
    'Das Projekt pausiert',
    'Etwas Dringendes geht vor',
    'Kommt nicht weiter, Helena weiß Bescheid',
  ]);
});

test('only_todos_are_rows_and_their_parts_stand_below', () => {
  const all = sortTodos(sources());
  const rows = [...all.needsYou, ...all.running, ...all.done, ...all.checked];
  const csv = rows.find(({ title }) => title === 'Summe einer CSV-Spalte ausgeben')!;

  expect(titles(rows)).not.toContain('Spalte finden');
  expect(titles(rows)).not.toContain('Ausgabe als Tabelle');
  expect(titles(csv.parts.map((part) => part))).toEqual(['Spalte finden', 'Zahlen addieren']);
});

test('ticked_order_moves_down', () => {
  const done = orders[8]!;
  const { done: open, checked } = sortTodos(sources(), new Set([done.id]));

  expect(titles(open)).not.toContain(done.title);
  expect(titles(checked)).toContain(done.title);
});

test('cost_reads_like_money', () => {
  expect(usd(1.239)).toBe('1,24 $');
  expect(usd(0)).toBe('0,00 $');
});

test('reason_of_an_approval_hides_nothing', () => {
  const [first, ...others] = todoCompany().sections.approvals;
  const approvals = [{ ...first!, reason: 'Löschen\u202e?' }, ...others];

  const { needsYou } = sortTodos(sources({ approvals }));

  expect(titles(needsYou)).toContain('Löschen⟨U+202E⟩?');
});
