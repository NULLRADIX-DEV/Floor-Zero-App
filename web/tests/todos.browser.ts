import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../src/App.svelte';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import { layout } from '../src/frame/layout.svelte';
import { setMotion } from '../src/motion/timing';
import { panel } from '../src/views/todos';
import Todos from '../src/views/todos/Todos.svelte';
import '../src/look/base.css';
import { forgetLastClick, setGuard } from './support/clicks';
import { late } from '../src/parts/late';
import { calm } from './support/frames';
import { forgetLate } from './support/late';
import { held } from './support/held';
import { pushingSource } from './support/todoCompany';
import { mountPlaceholder } from '../src/stage/placeholder/mount';

beforeEach(() => {
  setMotion(false);
  setGuard(0);
  forgetLastClick();
  forgetLate();
});

afterEach(() => {
  layout.close();
  layout.close();
  live.stop();
  setGuard(undefined);
});

async function open(world = pushingSource()) {
  live.start(world.source);
  await render(Todos);
  await calm();
  return world;
}

const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const tickBox = (title: string) => page.getByRole('checkbox', { name: `${title} abhaken` });
const headingOver = (text: string) => {
  const items = [...document.querySelectorAll('li')];
  const at = items.findIndex((item) => item.textContent!.includes(text));
  return items
    .slice(0, at + 1)
    .reverse()
    .map((item) => item.querySelector('h3')?.textContent)
    .find(Boolean);
};
const finished = 'Hilfetext ergänzen';
const running = 'Tests für die Summe schreiben';

type World = ReturnType<typeof pushingSource>;
const orderOf = (world: World, title: string) =>
  world.company.sections.orders.find((order) => order.title === title)!;
const idOf = (world: World, title: string) => orderOf(world, title).id;
const rowOf = (title: string) =>
  page.getByRole('listitem').filter({ has: page.getByText(title, { exact: true }) });

async function cancelOrder(title: string): Promise<void> {
  await button(`Mehr zu ${title}`).click();
  await page.getByRole('menuitem', { name: 'Abbrechen' }).click();
  await button('Auftrag abbrechen').click();
}

// stays first: live keeps what it has read
test('nothing_is_called_empty_before_it_is_read', async () => {
  live.start({ call: () => new Promise(() => {}), follow: () => () => {} });
  await render(Todos);

  await expect.element(page.getByText('Lädt …')).toBeVisible();
  await expect.element(page.getByText(/Nichts offen/)).not.toBeInTheDocument();
});

test('tick_goes_back_when_saving_fails', async () => {
  const world = pushingSource();
  let fail = () => {};
  world.source.call = () =>
    new Promise((_done, reject) => (fail = () => reject(new CallProblem('failed'))));
  await open(world);

  await tickBox(finished).click();
  await expect.element(tickBox(finished)).toBeChecked();
  fail();

  await expect.element(tickBox(finished)).not.toBeChecked();
  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Nicht gespeichert. Versuch es noch einmal.');
  expect(headingOver(finished)).toBe('Fertig');
});

test('ticked_order_moves_down', async () => {
  const world = pushingSource();
  const call = vi.spyOn(world.source, 'call');
  await open(world);

  expect(headingOver(finished)).toBe('Fertig');
  await tickBox(finished).click();

  expect(headingOver(finished)).toBe('Zuletzt abgehakt');
  expect(call).toHaveBeenCalledWith('orders.check', { orderId: expect.any(String) });
});

test('ticked_on_the_other_device_moves_too', async () => {
  const world = await open();
  const order = world.company.sections.orders.find(({ title }) => title === finished)!;

  world.push('orders', [{ ...order, state: 'checkedOff' }]);

  await expect.poll(() => headingOver(finished)).toBe('Zuletzt abgehakt');
  await expect.element(tickBox(finished)).toBeChecked();
});

test('cancel_asks_first', async () => {
  const world = pushingSource();
  const call = vi.spyOn(world.source, 'call');
  await open(world);
  const cancel = async () => {
    await button('Mehr zu Tests für die Summe schreiben').click();
    await page.getByRole('menuitem', { name: 'Abbrechen' }).click();
  };

  await cancel();
  await button('Nein').click();
  expect(call).not.toHaveBeenCalled();

  await cancel();
  await button('Auftrag abbrechen').click();
  const chosen = idOf(world, 'Tests für die Summe schreiben');
  expect(call.mock.calls).toEqual([['orders.cancel', { orderId: chosen }]]);
});

test('urgent_and_the_talk_are_one_click_away', async () => {
  const world = pushingSource();
  const call = vi.spyOn(world.source, 'call');
  await open(world);
  const order = world.company.sections.orders[0]!;

  await button('Mehr zu Tests für die Summe schreiben').click();
  await page.getByRole('menuitem', { name: 'Dringend' }).click();
  expect(call).toHaveBeenCalledWith('orders.urgent', { orderId: order.id });

  await page.getByText(order.title, { exact: true }).click();
  expect(layout.chat?.target).toEqual({ kind: 'person', id: order.chatId });
});

test('parts_stand_folded_below_their_order', async () => {
  await open();
  await expect.element(page.getByText('Spalte finden')).not.toBeInTheDocument();

  await button('2 Teile').click();

  await expect.element(page.getByText('Spalte finden')).toBeVisible();
});

test('number_in_the_header_counts_what_needs_you', async () => {
  await page.viewport(1440, 900);
  const world = pushingSource();
  live.start(world.source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  await calm();
  const entry = page.getByRole('navigation').getByRole('button', { name: /To-dos/ });

  // one question, two approvals, one plan
  await expect.element(entry).toHaveTextContent('To-dos 4');
  world.push('questions', [], [world.company.sections.questions[0]!.id]);
  await expect.element(entry).toHaveTextContent('To-dos 3');
});

test('a_tick_is_forgotten_once_the_host_has_it', async () => {
  const world = await open();
  const order = world.company.sections.orders.find(({ title }) => title === finished)!;

  await tickBox(finished).click();
  world.push('orders', [{ ...order, state: 'checkedOff' }]);
  await expect.poll(() => headingOver(finished)).toBe('Zuletzt abgehakt');
  await calm();
  world.push('orders', [{ ...order, state: 'done' }]);

  await expect.poll(() => headingOver(finished)).toBe('Fertig');
  await expect.element(tickBox(finished)).not.toBeChecked();
});

test('a_tick_waits_until_the_row_rests', async () => {
  setGuard(60_000);
  const world = pushingSource();
  const call = vi.spyOn(world.source, 'call');
  await open(world);

  await tickBox(finished).click();

  expect(call).not.toHaveBeenCalled();
  await expect.element(tickBox(finished)).not.toBeChecked();
});

test('a_slow_cancel_says_so_and_goes_out_once', async () => {
  const world = pushingSource();
  const answer = held<object>();
  const call = vi.fn(() => answer.promise as never);
  world.source.call = call;
  live.start(world.source);
  const sheet = await render(Todos);
  await calm();
  await cancelOrder(running);

  await expect.element(rowOf(running)).toMatchTextContent('Wird abgebrochen');
  await sheet.unmount();
  await render(Todos);
  await expect.element(rowOf(running)).toMatchTextContent('Wird abgebrochen');
  await button(`Mehr zu ${running}`).click();
  await expect.element(page.getByRole('menuitem', { name: 'Abbrechen' })).toBeDisabled();
  expect(call).toHaveBeenCalledOnce();
  // a cancel on its way is remembered, so it ends here
  answer.give({});
});

test('a_failed_cancel_is_said_and_can_be_repeated', async () => {
  const world = pushingSource();
  const call = vi.fn(() => Promise.reject(new CallProblem('refused', 'Der Auftrag läuft noch.')));
  world.source.call = call;
  await open(world);
  await cancelOrder(running);

  await expect.element(rowOf(running)).toMatchTextContent('Der Auftrag läuft noch.');
  await expect.element(rowOf(running)).not.toMatchTextContent('Wird abgebrochen');
  await cancelOrder(running);
  expect(call).toHaveBeenCalledTimes(2);
});

test('each_order_shows_what_it_has_used', async () => {
  await open();

  await expect.element(rowOf(finished)).toMatchTextContent('Verbrauch 0,90 $');
});

test('an_order_in_review_cannot_be_ticked', async () => {
  await open();
  const inReview = 'Semikolon als Trennzeichen erlauben';

  await expect.element(rowOf(inReview)).toMatchTextContent('In Prüfung');
  await expect.element(tickBox(inReview)).not.toBeInTheDocument();
});

async function failingAfterTheSheetClosed(press: () => Promise<void>): Promise<void> {
  const world = pushingSource();
  const answer = held<never>();
  world.source.call = () => answer.promise;
  live.start(world.source);
  const sheet = await render(Todos);
  await calm();
  await press();
  await sheet.unmount();
  answer.fail(new CallProblem('refused', 'Der Auftrag läuft noch.'));
}

test('a_cancel_that_fails_after_the_sheet_closed_is_still_told', async () => {
  await failingAfterTheSheetClosed(() => cancelOrder(running));

  await expect
    .poll(() => late.newest?.text)
    .toBe(`Auftrag „${running}“ nicht abgebrochen: Der Auftrag läuft noch.`);
});

test('a_tick_that_fails_after_the_sheet_closed_is_still_told', async () => {
  await failingAfterTheSheetClosed(() => tickBox(finished).click());

  await expect
    .poll(() => late.newest?.text)
    .toBe(`Auftrag „${finished}“ nicht abgehakt: Der Auftrag läuft noch.`);
});

test('a_state_is_said_only_where_the_heading_does_not', async () => {
  await open();

  expect(headingOver(running)).toBe('In Arbeit');
  await expect.element(rowOf(running)).not.toMatchTextContent('Läuft');
  await expect.element(rowOf(finished)).not.toMatchTextContent('Fertig ·');
  await expect
    .element(rowOf('Semikolon als Trennzeichen erlauben'))
    .toMatchTextContent('In Prüfung');
  await tickBox(finished).click();
  await expect.element(rowOf(finished)).not.toMatchTextContent('Abgehakt');
});

test('only_rows_with_a_box_are_moved_in', async () => {
  await open();
  const left = (element: Element) => element.getBoundingClientRect().left;
  const heading = left(page.getByRole('heading', { name: 'In Arbeit' }).element());

  expect(left(page.getByText(running, { exact: true }).element())).toBe(heading);
  expect(left(page.getByText(finished, { exact: true }).element())).toBeGreaterThan(heading);
});

test('a_long_title_takes_three_lines', async () => {
  const world = pushingSource();
  const long = 'Die Tests für die Summe noch einmal ganz von vorn schreiben '.repeat(8);
  Object.assign(orderOf(world, running), { title: long });
  await open(world);

  const shown = page.getByTitle(long).element() as HTMLElement;
  expect(shown.clientHeight).toBeLessThanOrEqual(
    3 * parseFloat(getComputedStyle(shown).lineHeight),
  );
});

test('a_cancel_on_its_way_over_a_fresh_state_goes_out_once', async () => {
  const world = pushingSource();
  const answer = held<never>();
  const call = vi.fn(() => answer.promise);
  world.source.call = call;
  await open(world);
  await cancelOrder(running);

  live.start(world.source);
  await calm();

  await expect.element(rowOf(running)).toMatchTextContent('Wird abgebrochen');
  expect(call).toHaveBeenCalledOnce();
  answer.fail(new CallProblem('failed'));
});

test('a_finished_order_no_longer_says_it_is_being_cancelled', async () => {
  const world = pushingSource();
  world.source.call = () => Promise.resolve({} as never);
  await open(world);
  await cancelOrder(running);
  await expect.element(rowOf(running)).toMatchTextContent('Wird abgebrochen');

  world.push('orders', [{ ...orderOf(world, running), state: 'done' }]);

  await expect.element(tickBox(running)).toBeVisible();
  await expect.element(rowOf(running)).not.toMatchTextContent('Wird abgebrochen');
});
