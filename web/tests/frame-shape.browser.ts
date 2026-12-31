import { createRawSnippet } from 'svelte';
import { afterEach, beforeEach, expect, test } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { mountPlaceholder } from '../src/stage/placeholder/mount';
import { live } from '../src/api/live.svelte';
import type { LiveSource } from '../src/api/source';
import { layout } from '../src/frame/layout.svelte';
import { ringOnlyByKey } from '../src/frame/ring';
import '../src/look/base.css';
import { setMotion } from '../src/motion/timing';
import Ask from '../src/parts/Ask.svelte';
import Part from '../src/parts/Part.svelte';
import Sheet from '../src/parts/Sheet.svelte';
import { sampleCompany } from '../src/sample/company';
import { sampleSource } from '../src/sample/sampleSource';
import { forgetLastClick } from './support/clicks';
import { calm } from './support/frames';
import Form from './support/Form.svelte';
import { standIns } from './support/panels';
import { ScriptedSource } from './support/scriptedSource';

const words = (text: string) =>
  createRawSnippet(() => ({ render: () => `<p class="words">${text}</p>` }));
const button = (name: string) => page.getByRole('button', { name, exact: true });
const rect = (selector: string) => document.querySelector(selector)!.getBoundingClientRect();

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  forgetLastClick();
});

afterEach(() => {
  layout.close();
  layout.close();
  forgetState();
  sessionStorage.clear();
});

// the store is shared, the next test starts without it
function forgetState(): void {
  const source = new ScriptedSource();
  live.start(source);
  source.last.batch({ epoch: 'none', seq: 1, fresh: true, changes: [] });
  live.stop();
}

function company(changes: object = {}, halted = false): LiveSource {
  const sample = sampleCompany();
  const host = sample.sections.host.map((view) => ({ ...view, motion: false, ...changes }));
  const alarm = sample.sections.alarm.map((view) => ({
    ...view,
    open: halted,
    since: sample.sections.host[0]!.since,
    unsaved: ['acme/shop', 'acme/docs'],
  }));
  return sampleSource({ ...sample, sections: { ...sample.sections, host, alarm } });
}

async function open(source = company()) {
  live.start(source);
  await render(App, { panels: standIns, mount: mountPlaceholder });
  await calm();
}

test('a_heading_has_no_ring_before_the_first_key', async () => {
  const stop = ringOnlyByKey();
  const heading = document.body.appendChild(document.createElement('h2'));
  heading.tabIndex = -1;

  heading.focus();
  expect(heading.hasAttribute('data-quiet')).toBe(true);

  await userEvent.keyboard('{Tab}');
  heading.blur();
  heading.focus();
  expect(heading.hasAttribute('data-quiet')).toBe(false);
  heading.remove();
  stop();
});

test('the_chat_of_a_narrow_window_leaves_the_head_free', async () => {
  await page.viewport(390, 844);
  await open();
  layout.openChat();
  await calm();

  expect(rect('aside').top).toBe(64);
  const stop = button('Anhalten').element();
  const { x, y, width, height } = stop.getBoundingClientRect();
  expect(stop.contains(document.elementFromPoint(x + width / 2, y + height / 2))).toBe(true);
});

test('a_sheet_keeps_the_room_of_its_scrollbar', async () => {
  await render(Sheet, { title: 'To-dos', onclose: () => {}, children: words('Nichts') });
  const body = getComputedStyle(document.querySelector('.body')!);

  expect(body.scrollbarGutter).toBe('stable');
  expect(body.paddingRight).toBe('12px');
});

test('one_person_waits_and_one_works_in_the_singular', async () => {
  await open();
  const numbers = () => document.querySelector('.numbers')!.textContent!.replace(/\s+/g, ' ');

  await expect.poll(numbers).toContain('1 wartet');
});

test('a_strip_in_a_narrow_window_has_room_and_its_button_below', async () => {
  await page.viewport(390, 844);
  await open(company({ phase: 'needsUpdate' }, true));
  layout.openPanel('todos');
  await expect.poll(() => document.querySelectorAll('.place > *').length).toBe(2);
  await calm();

  const [halt, update] = [...document.querySelectorAll('.place > *')].map((strip) =>
    strip.getBoundingClientRect(),
  );
  expect(halt!.top).toBe(64 + 8);
  expect(update!.top).toBe(halt!.bottom + 8);
  await expect.poll(() => rect('[data-part="sheet"]').top).toBe(update!.bottom + 8);
  for (const [name, text] of [
    ['Weitermachen', '.place .words'],
    ['Jetzt anpassen', '.place .strip > span'],
  ] as const) {
    const below = button(name).element().getBoundingClientRect();
    expect(below.top).toBeGreaterThanOrEqual(rect(text).bottom);
    expect(below.left).toBeCloseTo(rect(text).left, 0);
  }
});

test('switch_chips_and_tick_box_are_easy_to_hit_in_a_narrow_window', async () => {
  await page.viewport(390, 844);
  await render(Form);
  const labels = [...document.querySelectorAll('.check label, .switch label, .chips label')];

  expect(labels.length).toBeGreaterThan(3);
  for (const label of labels)
    expect(label.getBoundingClientRect().height).toBeGreaterThanOrEqual(32);
});

test('the_first_part_starts_where_a_list_starts', async () => {
  await render(Part, { title: 'Wartet', children: words('Plan') });

  expect(getComputedStyle(document.querySelector('section')!).marginTop).toBe('4px');
});

test('enter_on_a_deciding_button_says_what_to_press', async () => {
  await open(company({}, true));
  await expect.element(button('Weitermachen')).toBeVisible();

  button('Weitermachen').element().focus();
  await userEvent.keyboard('{Enter}');

  await expect.element(page.getByText('Mit der Leertaste bestätigen.').first()).toBeVisible();
  await expect.element(button('Weitermachen')).toBeVisible();
  await userEvent.keyboard('{Enter}');
  expect(document.querySelectorAll('.spacebar')).toHaveLength(1);
});

test('a_halt_from_another_day_ends_with_one_full_stop', async () => {
  await open(company({}, true));
  const since = () => document.querySelector('.place .words')?.textContent ?? '';

  await expect.poll(since).toContain('Alles steht seit');
  expect(since()).not.toContain('..');
});

test('strips_of_a_narrow_window_are_equally_wide', async () => {
  await page.viewport(390, 844);
  await open(company({ phase: 'needsUpdate' }, true));
  await expect.poll(() => document.querySelectorAll('.place > *').length).toBe(2);
  await calm();

  const widths = [...document.querySelectorAll('.place > *')].map(
    (strip) => strip.getBoundingClientRect().width,
  );
  expect(widths).toEqual([390 - 48, 390 - 48]);
});

test('a_failed_update_says_what_did_not_happen', async () => {
  const source = company({ phase: 'needsUpdate' });
  await open({ ...source, call: () => Promise.reject(new Error('boom')) });

  await button('Jetzt anpassen').click();

  await expect
    .element(page.getByText('Nicht angepasst. Versuch es noch einmal.').first())
    .toBeVisible();
});

test('the_buttons_of_a_question_stand_side_by_side', async () => {
  await render(Ask, {
    open: true,
    title: 'Auftrag abbrechen?',
    text: 'Was schon gearbeitet ist, bleibt im Zweig liegen.',
    action: 'Auftrag abbrechen',
    cancel: 'Weiterarbeiten lassen',
    onyes: () => {},
  });
  const box = (name: string) => button(name).element().getBoundingClientRect();

  expect(box('Auftrag abbrechen').top).toBe(box('Weiterarbeiten lassen').top);
  await page.viewport(390, 844);
  await expect
    .poll(() => box('Auftrag abbrechen').width - box('Weiterarbeiten lassen').width)
    .toBe(0);
});
