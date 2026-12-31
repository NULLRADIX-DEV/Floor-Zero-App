import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../src/App.svelte';
import { live } from '../src/api/live.svelte';
import { layout } from '../src/frame/layout.svelte';
import type { MountStage } from '../src/stage/stage';
import { panel } from '../src/views/log';
import { setGuard } from './support/clicks';
import { calm, frames } from './support/frames';
import { logLine, logLines, LogSource } from './support/logSource';

const mount: MountStage = () => ({
  update() {},
  cover() {},
  look() {},
  where: () => null,
  pause() {},
  destroy() {},
});

beforeEach(async () => {
  await page.viewport(1440, 900);
  // the double click guard is not what these tests are about
  setGuard(0);
});

afterEach(() => {
  layout.close();
  layout.close();
  live.stop();
  setGuard(undefined);
});

async function open(source: LogSource) {
  live.start(source);
  await render(App, { panels: [panel], mount });
  layout.openPanel('log');
  await calm();
  return source;
}

const scroller = () => document.querySelector<HTMLElement>('[data-part="sheet"] .body')!;
const entry = (text: string) => page.getByText(text, { exact: true });
const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const rows = () => document.querySelectorAll('.entries > li').length;

async function scrollTo(top: number): Promise<void> {
  scroller().scrollTop = top;
  await frames(3);
}

test('new_lines_arrive_on_top', async () => {
  const source = await open(new LogSource(logLines(5)));
  await expect.element(entry('Zeile 5')).toBeVisible();

  source.send(logLine(6));

  await expect.element(entry('Zeile 6')).toBeVisible();
  const top = (text: string) => entry(text).element().getBoundingClientRect().top;
  await expect.poll(() => top('Zeile 6') < top('Zeile 5')).toBe(true);
});

test('reading_further_down_stays_in_place', async () => {
  const source = await open(new LogSource(logLines(60)));
  await expect.element(entry('Zeile 60')).toBeVisible();
  await scrollTo(700);
  const read = document.querySelectorAll<HTMLElement>('.entries > li')[15]!;
  const before = read.getBoundingClientRect().top;

  source.send(...Array.from({ length: 12 }, (_, index) => logLine(61 + index)));

  await expect.element(button('12 neue Einträge')).toBeVisible();
  await frames(3);
  expect(Math.abs(read.getBoundingClientRect().top - before)).toBeLessThanOrEqual(2);
  await button('12 neue Einträge').click();
  await expect.element(entry('Zeile 72')).toBeVisible();
  expect(button(/neue Einträge/).elements()).toHaveLength(0);
});

test('twenty_thousand_lines_keep_the_page_small', async () => {
  const source = await open(new LogSource([]));
  await expect.element(entry('Noch ist nichts passiert.')).toBeVisible();

  source.send(...logLines(20_000));

  await expect.element(entry('Zeile 20000')).toBeVisible();
  expect(rows()).toBeGreaterThan(5);
  expect(rows()).toBeLessThan(200);
  await scrollTo(scroller().scrollHeight);
  expect(rows()).toBeLessThan(200);
  await expect.element(entry('Zeile 18001')).toBeVisible();
});

test('older_lines_load_on_scrolling', async () => {
  await open(new LogSource(logLines(150)));
  await expect.element(entry('Zeile 150')).toBeVisible();

  await scrollTo(scroller().scrollHeight);
  await expect.poll(() => scroller().scrollHeight).toBeGreaterThan(5000);
  await scrollTo(scroller().scrollHeight);

  await expect.element(entry('Zeile 1')).toBeVisible();
});

test('click_loads_the_full_text_once', async () => {
  const source = await open(new LogSource(logLines(3)));
  const whole = entry('Zeile 2');
  const asked = () => source.asked.filter(({ name }) => name === 'log.entry').length;

  await whole.click();
  await expect.element(entry('Zeile 2, ganz')).toBeVisible();
  await whole.click();
  await expect.element(entry('Zeile 2, ganz')).not.toBeInTheDocument();
  await whole.click();

  await expect.element(entry('Zeile 2, ganz')).toBeVisible();
  expect(asked()).toBe(1);
});

test('name_leads_to_the_talk', async () => {
  const [kai] = [{ personId: '00000000-0000-4000-8001-000000000003', who: 'Kai Nowak' }];
  await open(new LogSource([logLine(1, kai)]));
  const talk = vi.spyOn(layout, 'openChat');

  await page.getByRole('list', { name: 'Einträge' }).getByRole('button', { name: kai.who }).click();

  expect(talk).toHaveBeenCalledWith({ kind: 'person', id: kai.personId });
});

test('now_shows_everybody_with_time', async () => {
  await open(new LogSource([]));
  const now = page.getByRole('list', { name: 'Gerade jetzt' });

  await expect.element(now).toBeVisible();
  const people = now.getByRole('listitem').elements();
  expect(people).toHaveLength(8);
  for (const person of people) expect(person.querySelector('time')).not.toBeNull();
  expect(people[0]!.textContent).toContain('Bespricht');
  expect(people.at(-1)!.textContent).toContain('Ist frei');
});

test('empty_filter_offers_the_way_back', async () => {
  await open(new LogSource(logLines(3)));
  await expect.element(entry('Zeile 3')).toBeVisible();

  await page.getByRole('radio', { name: 'Fehler' }).click();
  await expect.element(entry('Dazu gibt es nichts.')).toBeVisible();
  await button('Filter zurücksetzen').click();

  await expect.element(entry('Zeile 3')).toBeVisible();
  await expect.element(page.getByRole('radio', { name: 'Alles' })).toBeChecked();
});

test('failed_page_can_be_loaded_again', async () => {
  const source = new LogSource(logLines(3));
  source.failing = true;
  await open(source);
  await expect.element(entry('Nicht geladen.')).toBeVisible();

  source.failing = false;
  await button('Noch einmal laden').click();

  await expect.element(entry('Zeile 3')).toBeVisible();
});

test('a_first_page_that_fails_says_nothing_of_older_ones', async () => {
  const source = new LogSource(logLines(3));
  source.failing = true;
  await open(source);

  await expect.element(entry('Nicht geladen.')).toBeVisible();
  await expect.element(page.getByText(/Ältere Einträge/)).not.toBeInTheDocument();
});

test('a_full_text_that_fails_is_said_and_can_be_loaded_again', async () => {
  const source = await open(new LogSource(logLines(3)));
  await expect.element(entry('Zeile 2')).toBeVisible();
  source.failing = true;
  await entry('Zeile 2').click();

  await expect.element(entry('Nicht geladen.')).toBeVisible();
  source.failing = false;
  await button('Noch einmal laden').click();
  await expect.element(entry('Zeile 2, ganz')).toBeVisible();
});

const long = 'Alexandra-Friederike von Hohenstein-Waldburg';

test('one_long_name_hides_nobody_on_a_narrow_window', async () => {
  await page.viewport(390, 844);
  await open(new LogSource([]));
  const list = page.getByRole('list', { name: 'Gerade jetzt' });
  await expect.element(list).toBeVisible();
  list.element().querySelector('button')!.textContent = long;

  for (const doing of list.element().querySelectorAll<HTMLElement>('.doing')) {
    expect(doing.clientWidth).toBeGreaterThan(90);
    expect(doing.scrollWidth).toBeLessThanOrEqual(doing.clientWidth);
  }
});

test('a_sentence_can_be_read_on_a_narrow_window', async () => {
  await page.viewport(390, 844);
  const text = 'Prüft die Änderung von Jonas an der Summe und schreibt auf, was noch fehlt';
  await open(new LogSource([logLine(1, { text })]));
  await expect.element(entry(text)).toBeVisible();

  const shown = entry(text).element();
  expect(shown.scrollWidth).toBeLessThanOrEqual(shown.clientWidth);
});

test('an_open_line_repeats_nothing', async () => {
  const source = new LogSource(logLines(3));
  const call = source.call;
  source.call = async (name, request) => {
    const answer = await call(name, request);
    if (name !== 'log.entry') return answer;
    return { ...(answer as object), text: 'Zeile 2', detail: 'summe.cs, Zeile 12' } as never;
  };
  await open(source);
  await entry('Zeile 2').click();

  await expect.element(entry('summe.cs, Zeile 12')).toBeVisible();
  expect(document.querySelector('.entries pre')!.textContent).toBe('summe.cs, Zeile 12');
});

test('names_can_be_hit_with_a_finger', async () => {
  await page.viewport(390, 844);
  await open(new LogSource([logLine(1, { personId: 'kai', who: 'Kai Nowak' })]));
  await expect.element(entry('Zeile 1')).toBeVisible();

  const targets = [...document.querySelectorAll<HTMLElement>('.log :is(button, label)')].filter(
    (target) => target.checkVisibility(),
  );
  expect(targets.length).toBeGreaterThan(8);
  for (const target of targets)
    expect(target.getBoundingClientRect().height).toBeGreaterThanOrEqual(32);
});
