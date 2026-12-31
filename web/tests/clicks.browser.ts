import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { createRawSnippet } from 'svelte';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import '../src/look/base.css';
import List from '../src/parts/List.svelte';
import Menu from '../src/parts/Menu.svelte';
import { deciding } from '../src/parts/deciding';
import { forgetLastClick, guardTime, setGuard } from './support/clicks';
import { calm, frames } from './support/frames';
import Form from './support/Form.svelte';
import { heldClock } from './support/heldClock';
import Orders from './support/Orders.svelte';
import Question from './support/Question.svelte';
import Views from './support/Views.svelte';

type Point = readonly [x: number, y: number];

const button = (name: string) => page.getByRole('button', { name, exact: true });
const clickAt = ([x, y]: Point) =>
  page.elementLocator(document.body).click({ position: { x, y }, force: true });
const middleOf = (element: Element): Point => {
  const { x, y, width, height } = element.getBoundingClientRect();
  return [x + width / 2, y + height / 2];
};

let below: HTMLButtonElement;
const reached = vi.fn();

beforeEach(async () => {
  await page.viewport(1024, 768);
  setGuard(60_000);
  forgetLastClick();
  await calm();
  // Without it the page itself lies above the button
  document.body.style.isolation = 'isolate';
  below = document.body.appendChild(document.createElement('button'));
  below.ariaLabel = 'Darunter';
  below.style.cssText = 'position: fixed; z-index: -1; inset: 0; width: 100%';
  below.onclick = reached;
  reached.mockClear();
});

afterEach(() => {
  vi.restoreAllMocks();
  below.remove();
  setGuard(undefined);
});

const yes = () => document.querySelectorAll('dialog button')[1]!;

async function openQuestion(): Promise<void> {
  const opener = button('Anhalten').element() as HTMLElement;
  opener.click();
  await expect.element(page.getByRole('alertdialog')).toBeVisible();
}

test('second_click_of_a_double_click_does_not_confirm', async () => {
  const onyes = vi.fn();
  await render(Question, { onyes });
  await openQuestion();
  const place = middleOf(yes());
  await userEvent.keyboard('{Escape}');
  const opener = button('Anhalten').element() as HTMLElement;
  opener.style.cssText = `position: fixed; left: ${place[0] - 20}px; top: ${place[1] - 18}px`;

  await clickAt(place);
  await clickAt(place);
  expect(document.querySelector('dialog')!.open).toBe(true);
  expect(onyes).not.toHaveBeenCalled();

  setGuard(0);
  await clickAt(place);
  expect(onyes).toHaveBeenCalledTimes(1);
});

test('question_that_moves_has_to_stand_still_again', async () => {
  const onyes = vi.fn();
  const clock = heldClock();
  await render(Question, { onyes });
  await openQuestion();
  await clock.rest();

  document.querySelector('dialog')!.style.marginTop = '40px';
  await frames(2);
  await clickAt(middleOf(yes()));
  expect(onyes).not.toHaveBeenCalled();

  await clock.rest();
  await clickAt(middleOf(yes()));
  expect(onyes).toHaveBeenCalledTimes(1);
});
test('keyboard_confirms_only_a_question_that_stood_still', async () => {
  const onyes = vi.fn();
  await render(Question, { onyes });
  await openQuestion();

  await userEvent.tab();
  expect(document.activeElement).toBe(yes());
  await userEvent.keyboard('{Enter}');
  expect(onyes).not.toHaveBeenCalled();

  setGuard(0);
  await userEvent.keyboard('{Enter}');
  expect(onyes).toHaveBeenCalledTimes(1);
});

test('double_click_on_the_way_back_reaches_nothing_below', async () => {
  await render(Question, { onyes: vi.fn() });
  await openQuestion();
  const place = middleOf(document.querySelector('dialog button')!);

  await clickAt(place);
  await clickAt(place);
  expect(document.querySelector('dialog')!.open).toBe(false);
  expect(reached).not.toHaveBeenCalled();

  setGuard(0);
  await clickAt(place);
  expect(reached).toHaveBeenCalledTimes(1);
});

test('double_click_on_the_cross_removes_one_line', async () => {
  await render(Form);
  const values = () => JSON.parse(document.querySelector('output')!.textContent!).folders;
  const input = page.getByRole('textbox', { name: 'Ordner 1' });
  await input.click();
  await userEvent.keyboard('{End}{Enter}zwei{Enter}drei{Enter}vier');
  const cross = middleOf(button('Ordner 1 entfernen').element());

  await clickAt(cross);
  await clickAt(cross);
  expect(values()).toEqual(['zwei', 'drei', 'vier']);
  setGuard(0);
  await clickAt(cross);
  expect(values()).toEqual(['drei', 'vier']);
});

test('double_click_on_a_menu_entry_reaches_nothing_below', async () => {
  const onclick = vi.fn();
  await render(Menu, { label: 'Mehr', entries: [{ text: 'Dringend', onclick }] });
  await button('Mehr').click();
  const place = middleOf(page.getByRole('menuitem').element());

  await clickAt(place);
  await clickAt(place);

  expect(onclick).toHaveBeenCalledTimes(1);
  expect(reached).not.toHaveBeenCalled();
});

test('click_that_closes_a_menu_does_nothing_else', async () => {
  await render(Menu, { label: 'Mehr', entries: [{ text: 'Dringend', onclick: vi.fn() }] });
  await button('Mehr').click();
  await expect.element(page.getByRole('menu')).toBeVisible();

  await clickAt([700, 500]);
  await expect.element(page.getByRole('menu')).not.toBeInTheDocument();
  expect(reached).not.toHaveBeenCalled();
  await clickAt([600, 400]);
  expect(reached).toHaveBeenCalledTimes(1);

  await button('Mehr').click();
  await expect.element(page.getByRole('menu')).toBeVisible();
  await button('Mehr').click();
  await expect.element(page.getByRole('menu')).not.toBeInTheDocument();
});

test('double_click_into_another_view_of_the_sheet_deletes_nothing', async () => {
  const ondelete = vi.fn();
  await render(Views, { ondelete });
  const place = middleOf(button('Öffnen').element());

  await clickAt(place);
  await clickAt(place);
  await expect.element(button('Löschen')).toBeVisible();
  expect(ondelete).not.toHaveBeenCalled();
  await clickAt(middleOf(button('Leeren').element()));
  expect(ondelete).toHaveBeenCalledTimes(1);
});

test('double_click_on_a_tick_ticks_one_row', async () => {
  await render(Orders, { entries: [1, 1, 1] });
  const ticked = () =>
    page
      .getByRole('checkbox')
      .elements()
      .filter((tick) => (tick as HTMLInputElement).checked).length;
  const place = middleOf(page.getByRole('checkbox').first().element());

  await clickAt(place);
  await clickAt(place);
  expect(ticked()).toBe(1);
  setGuard(0);
  await clickAt(place);
  expect(ticked()).toBe(2);
});

test('rows_added_by_themselves_leave_an_old_click_alone', async () => {
  const row = createRawSnippet((item: () => number) => ({
    render: () => `<span>${item()}</span>`,
  }));
  const items = [0];
  const list = await render(List<number>, { items, key: (item) => item, row });
  setGuard(100);
  const place: Point = [700, 500];

  for (let next = 1; next <= 5; next++) {
    await clickAt(place);
    await guardTime();
    items.unshift(next);
    await list.rerender({ items: [...items] });
  }

  expect(reached).toHaveBeenCalledTimes(5);
});

test('the_clicks_of_the_test_before_are_forgotten_every_time', async () => {
  const place: Point = [700, 500];
  await clickAt(place);

  // as between two short tests, within the guard time of the call before
  forgetLastClick();
  await clickAt(place);

  expect(reached).toHaveBeenCalledTimes(2);
});

test('a_second_click_does_not_hit_what_takes_the_place_of_a_decision', async () => {
  const yes = document.body.appendChild(document.createElement('button'));
  yes.style.cssText = 'position: fixed; left: 100px; top: 100px; width: 120px; height: 40px';
  const clock = heldClock();
  const guard = deciding();
  const stop = guard.watch(yes);
  const decided = vi.fn();
  yes.onclick = (event) => {
    if (!guard.allows(event)) return;
    decided();
    yes.remove();
  };
  await clock.rest();
  const place = middleOf(yes);

  await clickAt(place);
  await clickAt(place);
  stop();

  expect(decided).toHaveBeenCalledOnce();
  expect(reached).not.toHaveBeenCalled();
});
