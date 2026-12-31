import axe from 'axe-core';
import { createRawSnippet } from 'svelte';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent, type Locator } from 'vitest/browser';
import Gallery from '../src/gallery/Gallery.svelte';
import '../src/look/base.css';
import { setMotion } from '../src/motion/timing';
import Button from '../src/parts/Button.svelte';
import Check from '../src/parts/Check.svelte';
import Copy from '../src/parts/Copy.svelte';
import Field from '../src/parts/Field.svelte';
import ListField from '../src/parts/ListField.svelte';
import Markdown from '../src/parts/Markdown.svelte';
import Menu from '../src/parts/Menu.svelte';
import Meter from '../src/parts/Meter.svelte';
import Say from '../src/parts/Say.svelte';
import SecretField from '../src/parts/SecretField.svelte';
import Sheet from '../src/parts/Sheet.svelte';
import When from '../src/parts/When.svelte';
import { forgetLastClick, guardTime } from './support/clicks';
import { calm, frames, jumps, see, watch, type Seen } from './support/frames';
import { heldClock } from './support/heldClock';
import Form from './support/Form.svelte';
import Message from './support/Message.svelte';
import Orders from './support/Orders.svelte';
import People from './support/People.svelte';
import Question from './support/Question.svelte';

const words = (text: string) =>
  createRawSnippet(() => ({ render: () => `<span class="words">${text}</span>` }));
const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const press = (...keys: string[]) => userEvent.keyboard(keys.join(''));
const focused = () => document.activeElement as HTMLElement;
const values = () => JSON.parse(document.querySelector('output')!.textContent!);
const described = (element: Element) =>
  element
    .getAttribute('aria-describedby')
    ?.split(' ')
    .map((id) => document.getElementById(id)?.textContent?.trim())
    .join(' ');

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(true);
  forgetLastClick();
  await calm();
});

afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
  setMotion(false);
});

test('every_part_works_with_the_keyboard: button', async () => {
  const onclick = vi.fn();
  await render(Button, { onclick, children: words('Senden') });

  await userEvent.tab();
  await press('{Enter}', ' ');

  expect(onclick).toHaveBeenCalledTimes(2);
});

test('every_part_works_with_the_keyboard: fields', async () => {
  await render(Form);

  await userEvent.tab();
  await press('Ada');
  await userEvent.tab();
  await press('Zu groß', '{Enter}', 'Bitte teilen');

  expect(values()).toMatchObject({ name: 'Ada', reason: 'Zu groß\nBitte teilen' });
});

test('every_part_works_with_the_keyboard: list field', async () => {
  await render(Form);
  const line = (number: number) => page.getByRole('textbox', { name: `Ordner ${number}` });

  await line(1).click();
  await press('{End}', '{Enter}');
  await expect.element(line(2)).toHaveFocus();
  await press('D:/web', '{Enter}');
  await expect.element(line(3)).toHaveFocus();
  expect(values().folders).toEqual(['C:\\work', 'D:/web', '']);

  await press('{Backspace}');
  await expect.element(line(2)).toHaveFocus();
  await userEvent.tab({ shift: true });
  await press('{Enter}');
  expect(values().folders).toEqual(['D:/web']);
  await expect.element(line(1)).toHaveFocus();

  await button('Ordner 1 entfernen').click();
  await expect.element(button('Hinzufügen')).toHaveFocus();
  await press('{Enter}');
  await expect.element(line(1)).toHaveFocus();
  expect(values().folders).toEqual(['']);
});

test('every_part_works_with_the_keyboard: check, switch and chips', async () => {
  await render(Form);
  const checkbox = (name: string) => page.getByRole('checkbox', { name });

  focusOn(checkbox('Erst planen'));
  await press(' ');
  await userEvent.tab();
  expect(focused()).toBe(page.getByRole('switch', { name: 'Bewegung' }).element());
  await press(' ');
  await userEvent.tab();
  expect(focused()).toBe(page.getByRole('radio', { name: 'Alles' }).element());
  await press('{ArrowRight}');
  expect(values()).toMatchObject({ plan: true, motion: true, kind: 'messages', projects: [] });

  await userEvent.tab();
  await press(' ');
  await userEvent.tab();
  await press(' ');
  expect(values().projects).toEqual(['shop', 'docs']);
  await press(' ');
  expect(values().projects).toEqual(['shop']);
  await expect.element(checkbox('acme/shop')).toBeChecked();
});

function focusOn(locator: { element: () => Element }) {
  (locator.element() as HTMLElement).focus();
}

test('every_part_works_with_the_keyboard: rows', async () => {
  await render(People, { names: ['Helena', 'Kai', 'Mira'] });
  const toggles = page.getByRole('button', { expanded: false });
  await expect.poll(() => toggles.elements().length).toBe(3);

  focusOn(toggles.nth(0));
  await press('{Enter}');
  await expect.element(page.getByText('Alles über Helena')).toBeVisible();
  expect(focused().getAttribute('aria-expanded')).toBe('true');

  await press('{ArrowDown}', '{ArrowDown}', '{ArrowDown}');
  expect(focused().closest('li')!.textContent).toContain('Mira');
  await press('{Home}');
  expect(focused().closest('li')!.textContent).toContain('Helena');
  await press(' ');
  expect(document.body.textContent).not.toContain('Alles über Helena');
});

test('every_part_works_with_the_keyboard: menu', async () => {
  const outside = vi.fn();
  addEventListener('keydown', outside);
  await render(Question, { onyes: vi.fn() });
  const more = button('Mehr zu Summe einer Spalte');
  const entry = (name: string) => page.getByRole('menuitem', { name });

  focusOn(more);
  await press('{Enter}');
  await expect.element(entry('Dringend')).toHaveFocus();
  await press('{ArrowDown}');
  await expect.element(entry('Beenden')).toHaveFocus();
  outside.mockClear();
  await press('{Escape}');
  await expect.element(more).toHaveFocus();
  await expect.element(page.getByRole('menu')).not.toBeInTheDocument();
  expect(outside).not.toHaveBeenCalled();

  await press('{Enter}');
  await expect.element(entry('Dringend')).toHaveFocus();
  await press('{End}', '{Enter}');
  await expect.element(page.getByRole('alertdialog')).toBeVisible();
  removeEventListener('keydown', outside);
});

test('every_part_works_with_the_keyboard: sheet, say and copy', async () => {
  const [onclose, onback, onretry] = [vi.fn(), vi.fn(), vi.fn()];
  const write = vi.spyOn(navigator.clipboard, 'writeText').mockResolvedValue();
  await render(Sheet, {
    title: 'Projekte',
    onclose,
    back: { text: 'Alle Projekte', onclick: onback },
    children: words(''),
  });
  await render(Say, {
    kind: 'trouble',
    text: 'Der Verlauf ließ sich nicht laden.',
    action: { text: 'Noch einmal laden', onclick: onretry },
  });
  await render(Copy, { text: 'claude /login' });

  for (const name of ['Alle Projekte', 'Schließen', 'Noch einmal laden', 'Kopieren']) {
    focusOn(button(name));
    await press('{Enter}');
  }

  expect([onclose, onback, onretry].map((call) => call.mock.calls.length)).toEqual([1, 1, 1]);
  expect(write).toHaveBeenCalledWith('claude /login');
  await expect.element(button('Kopiert')).toHaveFocus();
});

test('copy_that_is_refused_selects_the_text', async () => {
  vi.spyOn(navigator.clipboard, 'writeText').mockRejectedValue(new Error());
  await render(Copy, { text: 'claude /login' });

  await button('Kopieren').click();

  await expect.element(button('Strg + C')).toBeVisible();
  expect(getSelection()!.toString()).toBe('claude /login');
});

test('busy_button_keeps_its_width_and_takes_no_second_click', async () => {
  const onclick = vi.fn();
  const submit = vi.fn((event: Event) => event.preventDefault());
  const form = document.body.appendChild(document.createElement('form'));
  form.onsubmit = submit;
  const props = { type: 'submit', onclick, children: words('Speichern') } as const;
  const { rerender } = await render(Button, props, { baseElement: form });
  const save = form.querySelector('button')!;
  const { width, height } = save.getBoundingClientRect();

  save.click();
  save.focus();
  await rerender({ busy: true });
  save.click();
  await press('{Enter}');

  expect(onclick).toHaveBeenCalledTimes(1);
  expect(submit).toHaveBeenCalledTimes(1);
  expect(save.getBoundingClientRect()).toMatchObject({ width, height });
  expect(document.activeElement).toBe(save);
  expect(save.getAttribute('aria-busy')).toBe('true');
  await expect.element(button('Speichern')).toBeInTheDocument();
  form.remove();
});

test('motion_off_stops_a_busy_button', async () => {
  await render(Button, { busy: true, children: words('Speichern') });
  await expect.poll(() => document.getAnimations().length).toBeGreaterThan(0);

  setMotion(false);
  await frames(2);

  const running = document.getAnimations().filter(({ playState }) => playState === 'running');
  expect(running).toEqual([]);
});

test('field_error_is_read_out', async () => {
  const problem = 'Bitte einen vollständigen Pfad angeben, zum Beispiel C:\\work.';
  const field = await render(Field, { label: 'Ordner', value: 'work', hint: 'Dein Ordner' });
  const input = page.getByRole('textbox', { name: 'Ordner' });
  expect(described(input.element())).toBe('Dein Ordner');
  await expect.element(input).toBeValid();

  await field.rerender({ problem });

  await expect.element(input).toBeInvalid();
  expect(described(input.element())).toBe(problem);
  await expect.element(page.getByRole('alert')).toHaveTextContent(problem);
  await field.unmount();

  await render(SecretField, { label: 'Passwort', isSet: true, value: null, problem });
  expect(described(page.getByRole('textbox', { name: 'Passwort' }).element())).toBe(problem);
});

test('problem_of_a_list_stands_at_its_line', async () => {
  const value = ['C:\\work', 'work', 'shop'];
  const at = (entry: number | null) => ({ entry, text: `Problem ${entry}` });
  const list = await render(ListField, { label: 'Ordner', value, problem: [at(1), at(2)] });
  const lines = () => page.getByRole('textbox').elements();

  expect(lines().map((line) => line.getAttribute('aria-invalid'))).toEqual([null, 'true', 'true']);
  expect(lines().map(described)).toEqual([undefined, 'Problem 1', 'Problem 2']);

  for (const problem of ['Problem null', [at(null)], [at(7)]] as const) {
    await list.rerender({ problem });
    const text = problem[0] instanceof Object ? problem[0].text : problem;
    expect(lines().every((line) => !line.hasAttribute('aria-invalid'))).toBe(true);
    expect(described(page.getByRole('group', { name: 'Ordner' }).element())).toBe(text);
  }
});

test('problem_moves_with_its_line', async () => {
  setMotion(false);
  const value = ['C:\\work', 'work', 'C:\\shop'];
  await render(ListField, { label: 'Ordner', value, problem: [{ entry: 1, text: 'Falsch' }] });
  const invalid = () =>
    page
      .getByRole('textbox')
      .elements()
      .filter((line) => line.ariaInvalid === 'true')
      .map((line) => (line as HTMLInputElement).value);
  expect(invalid()).toEqual(['work']);

  await button('Ordner 1 entfernen').click();
  await expect.poll(invalid).toEqual(['work']);
  await guardTime();
  await button('Ordner 1 entfernen').click();
  await expect.poll(invalid).toEqual([]);
  await expect.element(page.getByRole('alert')).not.toBeInTheDocument();
});

test('list_field_takes_several_pasted_lines', async () => {
  await render(Form);
  await page.getByRole('textbox', { name: 'Ordner 1' }).click();
  await press('{End}');
  const data = new DataTransfer();
  data.setData('text', '\\shop\r\nD:\\docs\n\nE:\\web\n');

  focused().dispatchEvent(
    new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }),
  );

  await expect.poll(() => values().folders).toEqual(['C:\\work\\shop', 'D:\\docs', 'E:\\web']);
  await expect.element(page.getByRole('textbox', { name: 'Ordner 3' })).toHaveFocus();
});

test('secret_field_never_shows_the_old_value', async () => {
  await render(Form, { isSet: true });
  const field = page.getByLabelText('Passwort', { exact: true });
  await expect.element(field).toHaveValue('gespeichert');
  await expect.element(field).toHaveAttribute('readonly');
  expect(values().secret).toBeNull();

  await button('Passwort ändern').click();
  await expect.element(field).toHaveFocus();
  await expect.element(field).toHaveValue('');
  await expect.element(field).toHaveAttribute('type', 'password');
  await press('neu');
  expect(values().secret).toBe('neu');

  await button('Passwort nicht ändern').click();
  await expect.element(field).toHaveValue('gespeichert');
  await expect.element(button('Passwort ändern')).toHaveFocus();
  expect(values().secret).toBeNull();
});

test.for([
  ['left', 'top'],
  ['right', 'top'],
  ['left', 'bottom'],
  ['right', 'bottom'],
] as const)('menu_opens_inside_the_window_in_one_line %s %s', async ([side, edge]) => {
  setMotion(false);
  await page.viewport(360, 600);
  const holder = document.body.appendChild(document.createElement('div'));
  Object.assign(holder.style, { position: 'fixed', [side]: '0', [edge]: '0' });
  await render(
    Menu,
    { label: 'Mehr', entries: [{ text: 'Auftrag beenden', onclick: vi.fn() }] },
    { baseElement: holder },
  );

  await button('Mehr').click();

  const { left, right, top, bottom, height } = page
    .getByRole('menu')
    .element()
    .getBoundingClientRect();
  expect(height).toBeLessThan(50);
  expect(Math.min(left, top)).toBeGreaterThanOrEqual(0);
  expect(right).toBeLessThanOrEqual(360);
  expect(bottom).toBeLessThanOrEqual(600);
  holder.remove();
});

// the guard time counts from where the question box has come to rest
async function clickWhenStill(clock: ReturnType<typeof heldClock>, target: Locator): Promise<void> {
  await expect.poll(() => document.querySelector('dialog')!.getAnimations()).toEqual([]);
  await clock.rest();
  await target.click();
}

test('question_box_gives_the_focus_back', async () => {
  const clock = heldClock();
  const onyes = vi.fn();
  await render(Question, { onyes });
  const dialog = page.getByRole('alertdialog', { name: 'Alles anhalten?' });

  for (const name of ['Anhalten', 'Mehr zu Summe einer Spalte']) {
    const opener = button(name);
    for (const leave of ['Escape', 'Abbrechen', 'Jetzt anhalten']) {
      focusOn(opener);
      await press('{Enter}');
      if (name !== 'Anhalten') {
        await expect.element(page.getByRole('menuitem', { name: 'Dringend' })).toHaveFocus();
        await press('{ArrowDown}', '{Enter}');
      }
      await expect.element(button('Abbrechen')).toHaveFocus();
      expect(described(dialog.element())).toContain('der Stand wird gesichert');

      if (leave === 'Escape') await press('{Escape}');
      else await clickWhenStill(clock, button(leave));
      await expect.element(opener).toHaveFocus();
    }
  }
  expect(onyes).toHaveBeenCalledTimes(2);
});

test('question_box_blocks_nothing_while_it_fades', async () => {
  await render(Question, { onyes: vi.fn() });
  await button('Anhalten').click();
  const dialog = document.querySelector('dialog')!;
  await expect.poll(() => see(dialog).opacity).toBe(1);

  await button('Abbrechen').click();
  await expect.poll(() => dialog.open).toBe(false);

  expect(see(dialog).opacity).toBeGreaterThan(0);
  const { x, y, width, height } = dialog.getBoundingClientRect();
  for (const [left, top] of [
    [x + width / 2, y + height / 2],
    [5, 890],
  ] as const)
    expect(document.elementFromPoint(left, top)?.closest('dialog')).toBeNull();
  await expect.poll(() => getComputedStyle(dialog).display).toBe('none');
});

test('question_box_turns_around_where_it_is', async () => {
  const { container } = await render(Question, { onyes: vi.fn() });
  const [stop] = container.querySelectorAll('button');
  const dialog = container.querySelector('dialog')!;
  const cancel = dialog.querySelector('button')!;
  stop!.click();
  await expect.poll(() => see(dialog).opacity).toBe(1);
  const seen: Seen[] = [];

  cancel.click();
  await watch(dialog, seen, () => see(dialog).opacity < 0.7);
  stop!.click();
  await watch(dialog, seen, () => see(dialog).opacity === 1);

  expect(dialog.open).toBe(true);
  expect(Math.min(...seen.map(({ opacity }) => opacity))).toBeGreaterThan(0);
  const largest = jumps(seen, 8);
  expect(largest.place).toBeLessThanOrEqual(2);
  expect(largest.opacity).toBeLessThanOrEqual(0.02);
});

test('sheet_heading_gets_the_focus', async () => {
  const props = { onclose: vi.fn(), children: words('') };
  const { rerender } = await render(Sheet, { title: 'Projekte', ...props });
  const heading = (name: string) => page.getByRole('heading', { name });
  await expect.element(heading('Projekte')).toHaveFocus();
  await expect.element(page.getByRole('region', { name: 'Projekte' })).toBeVisible();

  focused().blur();
  await rerender({ title: 'acme/shop' });
  await expect.element(heading('acme/shop')).toHaveFocus();

  focusOn(button('Schließen'));
  await rerender({ title: 'acme/docs' });
  await expect.element(button('Schließen')).toHaveFocus();
});

test('row_keeps_the_focus_when_the_order_changes', async () => {
  const { rerender } = await render(People, { names: ['Helena', 'Kai', 'Mira'] });
  focusOn(button('Helena'));

  await rerender({ names: ['Kai', 'Mira', 'Helena'] });
  await expect.element(button('Helena')).toHaveFocus();
  await rerender({ names: ['Helena', 'Kai', 'Mira'] });
  await expect.element(button('Helena')).toHaveFocus();

  focused().blur();
  await rerender({ names: ['Mira', 'Kai', 'Helena'] });
  await frames(2);
  expect(focused()).toBe(document.body);
});

test('row_opens_on_a_click_anywhere_but_on_its_controls', async () => {
  const onpick = vi.fn();
  await render(People, { names: ['Helena', 'Kai'], onpick });

  await page.getByText('14:24').nth(1).click({ force: true });
  expect(onpick.mock.calls).toEqual([['Kai']]);
  await button('Helena').click();
  expect(onpick).toHaveBeenCalledTimes(1);
});

test('narrow_row_puts_the_third_column_below', async () => {
  const holder = document.body.appendChild(document.createElement('div'));
  await render(People, { names: ['Kai'] }, { baseElement: holder });
  const cells = () =>
    ['14:24', 'Kai', 'Ändert summe.cs'].map((text) =>
      page.getByText(text, { exact: true }).element().getBoundingClientRect(),
    );

  holder.style.width = '600px';
  expect(new Set(cells().map(({ top }) => Math.round(top))).size).toBe(1);

  holder.style.width = '300px';
  const [time, name, sentence] = cells();
  expect(Math.round(name!.top)).toBe(Math.round(time!.top));
  expect(sentence!.top).toBeGreaterThanOrEqual(name!.bottom);
  expect(sentence!.width).toBeGreaterThan(250);
  holder.remove();
});
test('meter_tells_nothing_measured_from_zero', async () => {
  const { rerender } = await render(Meter, { label: 'Woche', value: 0.72 });
  const meter = page.getByRole('meter', { name: 'Woche' });
  await expect.element(meter).toHaveAttribute('aria-valuenow', '72');
  await expect.element(page.getByText('72 %')).toBeVisible();

  await rerender({ value: 0 });
  await expect.element(page.getByText('0 %')).toBeVisible();
  await rerender({ value: 1.2 });
  await expect.element(meter).toHaveAttribute('aria-valuenow', '100');
  await rerender({ value: null });
  await expect.element(page.getByText('noch nichts gemessen')).toBeVisible();
  await expect.element(meter).not.toBeInTheDocument();
});

test('all_times_share_one_clock', async () => {
  vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
  vi.setSystemTime(new Date(2026, 11, 30, 23, 59, 30));
  const at = new Date(2026, 11, 30, 14, 24).toISOString();
  const times = await Promise.all([1, 2, 3].map(() => render(When, { at })));
  const texts = () =>
    page
      .getByRole('time')
      .elements()
      .map(({ textContent }) => textContent);

  expect(texts()).toEqual(['14:24', '14:24', '14:24']);
  expect(vi.getTimerCount()).toBe(1);
  await expect
    .element(page.getByRole('time').first())
    .toHaveAttribute('title', 'Mittwoch, 30. Dezember 2026 um 14:24');

  vi.advanceTimersByTime(40_000);
  await expect.poll(texts).toEqual(['gestern 14:24', 'gestern 14:24', 'gestern 14:24']);

  for (const time of times) await time.unmount();
  await expect.poll(() => vi.getTimerCount()).toBe(0);
});

test('long_word_does_not_leave_the_card', async () => {
  const word = 'Donaudampfschifffahrtsgesellschaft'.repeat(6);
  const samples = [
    word,
    `\`${word}\``,
    `\`\`\`\n${word}\n\`\`\``,
    `| ${word} | ${word} |\n|---|---|\n| a | b |`,
    `- ${word}\n\n> ${word}\n\n# ${word}`,
    `https://example.org/${word}`,
    'x'.repeat(65_536),
    `\`\`\`\n${'x'.repeat(65_536)}\n\`\`\``,
    'summe.cs\n'.repeat(7000),
  ];
  const holder = document.body.appendChild(document.createElement('div'));
  holder.style.width = '340px';

  for (const tone of ['mine', 'other', 'asks'] as const)
    for (const text of samples) {
      const card = await render(Message, { tone, text }, { baseElement: holder });
      expect(holder.textContent!.length).toBeGreaterThan(100);
      expect(holder.scrollWidth, `${tone} ${text.slice(0, 40)}`).toBeLessThanOrEqual(340);
      await card.unmount();
    }
  holder.remove();
});

test('only_text_that_scrolls_can_be_reached_with_tab', async () => {
  const holder = document.body.appendChild(document.createElement('div'));
  holder.style.width = '340px';
  const code = (text: string) => `\`\`\`\n${text}\n\`\`\``;
  const { rerender } = await render(Markdown, { text: code('short') }, { baseElement: holder });
  const stop = () => holder.querySelector('pre')!.getAttribute('tabindex');
  await frames(2);
  expect(stop()).toBeNull();

  await rerender({ text: code('x'.repeat(100)) });
  await expect.poll(stop).toBe('0');
  holder.style.width = '1200px';
  await expect.poll(stop).toBeNull();
  holder.remove();
});

test('foreign_picture_is_not_loaded in the page', async () => {
  const text =
    '![Skizze](https://example.org/plan.png)\n\n<img src="https://example.org/x.png" onerror="window.hacked = true"><script>window.hacked = true</script>';
  const { container } = await render(Markdown, { text });
  await frames(3);

  expect(container.querySelectorAll('img, script')).toHaveLength(0);
  expect(container.textContent).toContain('<script>');
  expect('hacked' in window).toBe(false);
  await expect.element(page.getByRole('link', { name: 'Skizze' })).toBeVisible();
});

test('tab_leaves_an_open_menu', async () => {
  await render(Question, { onyes: vi.fn() });
  focusOn(button('Mehr zu Summe einer Spalte'));
  await press('{Enter}');
  await expect.element(page.getByRole('menuitem', { name: 'Dringend' })).toHaveFocus();

  await userEvent.tab();

  await expect.element(page.getByRole('menu')).not.toBeInTheDocument();
});

test('disabled_menu_entry_cannot_be_picked', async () => {
  const onentry = vi.fn();
  setMotion(false);
  await render(Orders, { entries: [3], onentry });
  await button('Mehr zu 0').click();
  await expect.element(page.getByRole('menuitem', { name: 'Eintrag 0' })).toHaveFocus();

  await page.getByRole('menuitem', { name: 'Eintrag 1' }).click({ force: true });
  expect(onentry).not.toHaveBeenCalled();
  focusOn(page.getByRole('menuitem', { name: 'Eintrag 0' }));
  await press('{ArrowDown}');
  await expect.element(page.getByRole('menuitem', { name: 'Eintrag 2' })).toHaveFocus();
});

test('check_and_say_tell_their_problem', async () => {
  const check = await render(Check, { label: 'Erst planen', checked: false, hint: 'Wie zuletzt' });
  const box = page.getByRole('checkbox', { name: 'Erst planen' });
  expect(described(box.element())).toBe('Wie zuletzt');
  await expect.element(box).toBeValid();

  await check.rerender({ problem: 'Nicht gespeichert.' });
  expect(described(box.element())).toBe('Nicht gespeichert.');
  await expect.element(box).toBeInvalid();
  await check.unmount();

  const say = await render(Say, { kind: 'empty', text: 'Nichts offen.' });
  await expect.element(page.getByRole('alert')).not.toBeInTheDocument();
  await say.rerender({ kind: 'trouble', text: 'Nicht geladen.' });
  await expect.element(page.getByRole('alert')).toHaveTextContent('Nicht geladen.');
});

test('arrows_stay_in_their_column_whatever_the_menus_hold', async () => {
  await render(Orders, { entries: [2, 1, 3] });
  const tick = (id: number) => page.getByRole('checkbox', { name: `Auftrag ${id} abhaken` });

  focusOn(button('Mehr zu 0'));
  for (const [key, id] of [
    ['{ArrowDown}', 1],
    ['{ArrowDown}', 2],
    ['{ArrowUp}', 1],
    ['{ArrowUp}', 0],
  ] as const) {
    await press(key);
    await expect.element(button(`Mehr zu ${id}`)).toHaveFocus();
  }

  focusOn(tick(0));
  await press('{ArrowDown}');
  await expect.element(tick(1)).toHaveFocus();
});

test('tick_without_a_label_is_easy_to_hit', async () => {
  const onpick = vi.fn();
  setMotion(false);
  await render(Orders, { entries: [1], onpick });
  const tick = page.getByRole('checkbox');
  const { x, y, width, height } = tick.element().getBoundingClientRect();
  const row = page.getByRole('listitem').element().getBoundingClientRect();
  expect(x).toBe(row.x);

  await page
    .elementLocator(document.body)
    .click({ position: { x: x + width / 2 + 11, y: y + height / 2 }, force: true });

  await expect.element(tick).toBeChecked();
  expect(onpick).not.toHaveBeenCalled();
  expect(tick.element().closest('label')!.getBoundingClientRect().width).toBeGreaterThanOrEqual(24);
});

test('row_with_controls_has_a_name_of_its_own', async () => {
  const onpick = vi.fn();
  await render(Orders, { entries: [1], onpick });

  focusOn(button('Auftrag 0'));
  await press('{Enter}');

  expect(onpick).toHaveBeenCalledTimes(1);
});

test.for(['strong', 'quiet', 'plain'] as const)('disabled_button_stays_dark %s', async (tone) => {
  setMotion(false);
  await render(Button, { tone, disabled: true, children: words('Freigeben') });
  const disabled = button('Freigeben').element();
  const look = () => {
    const { backgroundColor, color, boxShadow } = getComputedStyle(disabled);
    return { backgroundColor, color, boxShadow };
  };
  const before = look();

  await button('Freigeben').hover({ force: true });

  expect(disabled.matches(':hover')).toBe(true);
  expect(look()).toEqual(before);
});

test('enter_of_an_input_method_adds_no_line', async () => {
  await render(Form);
  const line = page.getByRole('textbox', { name: 'Ordner 1' });
  focusOn(line);
  const enter = { key: 'Enter', bubbles: true, cancelable: true };

  line.element().dispatchEvent(new KeyboardEvent('keydown', { ...enter, isComposing: true }));
  await frames(2);
  expect(values().folders).toHaveLength(1);
  line.element().dispatchEvent(new KeyboardEvent('keydown', enter));
  await expect.poll(() => values().folders).toHaveLength(2);
});

test('held_key_neither_removes_nor_adds_a_line', async () => {
  await render(Form);
  focusOn(page.getByRole('textbox', { name: 'Ordner 1' }));
  await press('{End}', '{Enter}');
  await expect.element(page.getByRole('textbox', { name: 'Ordner 2' })).toHaveFocus();

  for (const key of ['Backspace', 'Enter']) {
    const held = new KeyboardEvent('keydown', {
      key,
      repeat: true,
      bubbles: true,
      cancelable: true,
    });
    focused().dispatchEvent(held);
    await frames(2);
    expect(values().folders).toEqual(['C:\\work', '']);
  }
});

test('long_text_field_stops_growing_at_eight_lines', async () => {
  const { rerender } = await render(Field, { label: 'Grund', value: 'a', grows: true });
  const height = () => page.getByRole('textbox').element().getBoundingClientRect().height;
  const one = height();

  await rerender({ value: 'a\n'.repeat(4) });
  expect(height()).toBeGreaterThan(one * 2);
  await rerender({ value: 'a\n'.repeat(40) });
  expect(height()).toBeLessThan(9 * 21 + 24);
  expect(height()).toBeGreaterThan(8 * 21);
});

test('meter_draws_its_part', async () => {
  setMotion(false);
  const { container } = await render(Meter, { label: 'Woche', value: 0.72 });
  const track = container.querySelector('.track')!.getBoundingClientRect();
  const bar = container.querySelector('.bar')!;

  expect(bar.getBoundingClientRect().width / track.width).toBeCloseTo(0.72);
  expect(bar.getBoundingClientRect().height).toBe(2);
  expect(getComputedStyle(bar).backgroundColor).not.toBe('rgba(0, 0, 0, 0)');
});

test('sign_of_an_open_row_turns', async () => {
  setMotion(false);
  const { container } = await render(People, { names: ['Kai'] });
  const turned = () => getComputedStyle(container.querySelector('.sign')!).rotate;
  expect(turned()).toBe('none');

  await page.getByText('14:24').click();

  await expect.poll(turned).toBe('180deg');
});

test('rows_below_glide_when_a_row_opens_and_closes', async () => {
  const { container } = await render(People, { names: ['Helena', 'Kai', 'Mira'] });
  const [helena, kai] = container.querySelectorAll('li');
  const toggle = helena!.querySelector<HTMLElement>('.whole')!;
  const home = see(kai!);
  const seen = [home];

  toggle.click();
  await expect.poll(() => kai!.getAnimations().length).toBeGreaterThan(0);
  await watch(kai!, seen);
  const way = seen.at(-1)!.y - home.y;
  expect(way).toBeGreaterThan(20);
  expect(jumps(seen, way).place).toBeLessThanOrEqual(2);

  const back = [see(kai!)];
  toggle.click();
  await watch(kai!, back, () => see(kai!).y < back[0]!.y - way / 3);
  toggle.click();
  await frames(1);
  await watch(kai!, back);
  expect(back.at(-1)!.y).toBe(home.y + way);
  expect(jumps(back, way).place).toBeLessThanOrEqual(2);
});

test('new_title_leaves_a_field_alone', async () => {
  const field = document.body.appendChild(document.createElement('textarea'));
  const props = { onclose: vi.fn(), children: words('') };
  const { rerender } = await render(Sheet, { title: 'acme/shop', ...props });
  field.focus();

  await rerender({ title: 'acme/docs' });
  await press('Nimm Semikolon');

  expect(field.value).toBe('Nimm Semikolon');
  field.remove();
});

test.for(['- ', '> ', '1. '])('deep_nesting_stays_in_the_card %s', async (mark) => {
  const holder = document.body.appendChild(document.createElement('div'));
  holder.style.width = '340px';
  const step = ' '.repeat(mark.length);
  const text = Array.from({ length: 40 }, (_, level) =>
    mark === '> ' ? '' : `${step.repeat(level)}${mark}Ebene ${level}`,
  ).join('\n');

  await render(
    Message,
    { tone: 'other', text: mark === '> ' ? `${mark.repeat(40)}Ebene` : text },
    { baseElement: holder },
  );

  const words = document.createRange();
  for (const element of holder.querySelectorAll('p, li')) {
    words.selectNodeContents(element);
    expect(words.getBoundingClientRect().right).toBeLessThanOrEqual(
      holder.getBoundingClientRect().right,
    );
  }
  expect(holder.scrollWidth).toBeLessThanOrEqual(340);
  holder.remove();
});
const galleryAt = async (width: number) => {
  setMotion(false);
  await page.viewport(width, 900);
  const gallery = await render(Gallery);
  await frames(3);
  return gallery;
};

test.for([360, 960, 1440, 2560])('gallery_stays_inside_the_window %i', async (width) => {
  const { container } = await galleryAt(width);
  const outside = [...container.querySelectorAll<HTMLElement>('main *')]
    .filter((element) => {
      const scroller = element.parentElement!.closest('pre, .wide');
      const { right, left, width: own } = element.getBoundingClientRect();
      return !scroller && own > 0 && !element.closest('.unseen') && (right > width || left < 0);
    })
    .map((element) => `${element.tagName}.${element.className}`);

  expect(outside).toEqual([]);
});

test.for([360, 1440])('gallery_has_no_barriers %i', async (width) => {
  const { container } = await galleryAt(width);
  const { violations } = await axe.run(container);
  const told = violations.map(({ id, nodes }) => `${id}: ${nodes.map(({ html }) => html).join()}`);

  expect(container.querySelectorAll('section').length).toBeGreaterThan(14);
  expect(told).toEqual([]);
});
