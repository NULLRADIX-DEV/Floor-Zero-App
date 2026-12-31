import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import '../src/look/base.css';
import { sampleCompany } from '../src/sample/company';
import Memory from '../src/views/memory/Memory.svelte';
import { forgetLastClick, setGuard } from './support/clicks';
import { changedSource } from './support/company';
import { held } from './support/held';

const sample = () => sampleCompany().calls['memory.search']({ words: '', branch: null });

beforeEach(() => {
  setGuard(0);
  forgetLastClick();
});

afterEach(() => {
  vi.useRealTimers();
  setGuard(undefined);
  live.stop();
});

async function open(calls: Parameters<typeof changedSource>[1] = {}) {
  live.start(changedSource({}, calls));
  await render(Memory);
}

const button = (name: string | RegExp) => page.getByRole('button', { name });
const shown = () => document.body.textContent!.replace(/\s+/g, ' ');

test('memory_is_grouped_by_branch', async () => {
  const { branches, entries } = sample();
  const more = { ...entries[0]!, id: 'more', title: 'Anrede' };
  await open({ 'memory.search': () => ({ branches, entries: [...entries, more] }) });

  await expect
    .poll(() => [...document.querySelectorAll('h3')].map((h) => h.textContent))
    .toEqual(['Firma', 'acme/shop', 'Entwicklung', 'Kai Nowak']);
  const firm = document.querySelector('[data-group]')!;
  expect(firm.textContent).toContain('Sprache');
  expect(firm.textContent).toContain('Anrede');
});

test('deleting_asks_first', async () => {
  const remove = vi.fn(() => ({}));
  await open({ 'memory.delete': remove });
  await button('Sprache löschen').click();
  expect(remove).not.toHaveBeenCalled();

  await page.getByRole('alertdialog').getByRole('button', { name: 'Löschen' }).click();

  await expect.poll(() => remove.mock.calls).toEqual([[{ id: sample().entries[0]!.id }]]);
});

test('failed_saving_keeps_the_text', async () => {
  await open({
    'memory.save': () => {
      throw new CallProblem('refused', 'Der Eintrag wurde inzwischen geändert.');
    },
  });
  await button('Sprache ändern').click();
  const text = page.getByLabelText('Text');
  await text.fill('Mein eigener Satz.');
  await button('Speichern').click();

  await expect.element(page.getByRole('alert')).toBeVisible();
  expect(shown()).toContain('Nicht gespeichert. Dein Text steht noch im Feld.');
  expect(shown()).toContain('Der Eintrag wurde inzwischen geändert.');
  await expect.element(text).toHaveValue('Mein eigener Satz.');
});

test('saving_sends_the_time_that_was_read', async () => {
  const save = vi.fn(() => ({}));
  await open({ 'memory.save': save });
  await button('Sprache ändern').click();
  await page.getByLabelText('Text').fill('Kurz.');
  await button('Speichern').click();

  const { id, branch, title, changedAt } = sample().entries[0]!;
  await expect
    .poll(() => save.mock.calls)
    .toEqual([[{ id, branch, title, text: 'Kurz.', changedAt }]]);
});

test('a_new_entry_chooses_its_place', async () => {
  const save = vi.fn(() => ({}));
  await open({ 'memory.save': save });
  await button('Neuer Eintrag').click();
  await page.getByRole('radio', { name: 'acme/shop' }).click();
  await page.getByLabelText('Titel').fill('Währung');
  await page.getByLabelText('Text').fill('Preise in Euro.');
  await button('Speichern').click();

  await expect
    .poll(() => save.mock.calls)
    .toEqual([
      [
        {
          id: null,
          branch: 'project:acme/shop',
          title: 'Währung',
          text: 'Preise in Euro.',
          changedAt: null,
        },
      ],
    ]);
});

test('searching_waits_for_a_pause', async () => {
  const asked: string[] = [];
  await open({
    'memory.search': (request) => {
      asked.push(request.words);
      return sampleCompany().calls['memory.search'](request);
    },
  });
  await expect.poll(shown).toContain('Sprache');
  asked.length = 0;
  // the test lets the pause pass, however long typing takes
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  await page.getByLabelText('Suchen').fill('Semikolon');

  expect(asked).toEqual([]);
  await vi.advanceTimersByTimeAsync(299);
  expect(asked).toEqual([]);
  await vi.advanceTimersByTimeAsync(1);
  vi.useRealTimers();
  await expect.poll(() => asked).toEqual(['Semikolon']);
  await expect.poll(shown).not.toContain('Sprache');
  expect(shown()).toContain('Trennzeichen');
});

test('nothing_kept_yet_and_nothing_found', async () => {
  const { branches } = sample();
  await open({ 'memory.search': () => ({ branches, entries: [] }) });

  await expect.poll(shown).toContain('Hier sammelt das Team, was es sich merken soll.');
  await page.getByLabelText('Suchen').fill('zzz');
  await expect.poll(shown).toContain('Nichts gefunden.');
});

test('unread_memory_can_be_tried_again', async () => {
  let fails = true;
  await open({
    'memory.search': (request) => {
      if (fails) throw new CallProblem('database');
      return sampleCompany().calls['memory.search'](request);
    },
  });
  await expect.element(page.getByRole('alert')).toHaveTextContent('Nicht geladen.');

  fails = false;
  await button('Noch einmal laden').click();

  await expect.poll(shown).toContain('Trennzeichen');
});

test('an_edited_entry_stays_through_a_search', async () => {
  await open();
  await button('Sprache ändern').click();
  await page.getByLabelText('Text').fill('Halb geschrieben.');

  await page.getByLabelText('Suchen').fill('Semikolon');
  await expect.poll(shown).not.toContain('Arbeitsweise');

  await expect.element(page.getByLabelText('Text')).toHaveValue('Halb geschrieben.');
});

const confirmDelete = async () => {
  await button('Sprache löschen').click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Löschen' }).click();
};

test('a_slow_delete_shows_on_its_entry', async () => {
  const answer = held<object>();
  await open({ 'memory.delete': () => answer.promise as never });
  await confirmDelete();

  await expect.element(button('Sprache löschen')).toHaveAttribute('aria-busy', 'true');
  await expect.element(button('Sprache ändern')).toBeDisabled();
});

test('a_failed_delete_is_said', async () => {
  await open({
    'memory.delete': () => {
      throw new CallProblem('refused', 'Der Eintrag bleibt.');
    },
  });
  await confirmDelete();

  await expect.element(page.getByRole('alert')).toMatchTextContent('Der Eintrag bleibt.');
});

test('a_saving_entry_cannot_be_left', async () => {
  const answer = held<object>();
  await open({ 'memory.save': () => answer.promise as never });
  await button('Sprache ändern').click();
  await button('Speichern').click();

  await expect.element(button('Abbrechen')).toBeDisabled();
  answer.give({});
  await expect.element(button('Sprache ändern')).toBeVisible();
});

test('a_new_entry_has_a_title', async () => {
  await open();
  await button('Neuer Eintrag').click();

  await expect.element(page.getByRole('heading', { name: 'Neuer Eintrag' })).toBeVisible();
});

test('the_line_above_an_edited_entry_stays', async () => {
  await open();
  await button('Sprache ändern').click();

  const form = document.querySelector('[data-group] form')!;
  expect(getComputedStyle(form).borderTopWidth).toBe('1px');
});

test('escape_closes_only_the_entry_and_the_focus_returns', async () => {
  await open();
  await button('Sprache ändern').click();
  await userEvent.keyboard(' neu{Escape}');

  await expect.element(button('Speichern')).not.toBeInTheDocument();
  await expect.element(button('Sprache ändern')).toHaveFocus();
});

test('a_cancelled_new_entry_gives_the_focus_back', async () => {
  await open();
  await button('Neuer Eintrag').click();
  await button('Abbrechen').click();

  await expect.element(button('Neuer Eintrag')).toHaveFocus();
});

test('a_failed_save_is_said_in_one_piece', async () => {
  await open({
    'memory.save': () => {
      throw new CallProblem('failed');
    },
  });
  await button('Sprache ändern').click();
  await button('Speichern').click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Nicht gespeichert. Versuch es noch einmal. Dein Text steht noch im Feld.');
});
