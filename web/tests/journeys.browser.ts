import { expect, test, vi } from 'vitest';
import { page, userEvent } from 'vitest/browser';
import { live } from '../src/api/live.svelte';
import type { ApprovalView, ChatEntry, QuestionView } from '../src/api/types.gen';
import { layout } from '../src/frame/layout.svelte';
import { frames } from './support/frames';
import {
  apart,
  change,
  copy,
  deskAt,
  everyJourneyStartsAfresh,
  fewTodos,
  kai,
  landing,
  middle,
  nav,
  newest,
  open,
  order,
  pause,
  personAt,
  personOf,
  question,
  quiet,
  rectOf,
  started,
  stream,
  timo,
} from './support/journeys';
import { pushingSample } from './support/pushing';

everyJourneyStartsAfresh();

const entryFor = (asked: QuestionView): ChatEntry => ({
  id: `entry-${asked.id}`,
  chatId: asked.chatId!,
  at: new Date().toISOString(),
  kind: 'question',
  sender: 'person',
  personId: asked.personId,
  text: asked.text,
  read: false,
  question: asked,
  approval: null as ApprovalView | null,
  plan: null,
  preview: null,
});

test('sentence_travels_into_the_chat', async () => {
  await open();
  layout.openChat();
  const field = page.getByRole('textbox', { name: /Nachricht an/ });
  await expect.element(field).toBeVisible();
  await pause(600);
  const from = rectOf(field.element());

  await field.fill('Bitte auch die Tests');
  await userEvent.keyboard('{Enter}');
  const flying = await started();
  const bubble = page.getByText('Bitte auch die Tests', { exact: true }).elements();
  const goal = bubble.find((element) => element.closest('[data-entry]'))!;

  expect(flying.textContent).toBe('Bitte auch die Tests');
  expect(Math.abs(rectOf(flying).x - from.x)).toBeLessThan(60);
  expect(Math.abs(rectOf(flying).y - from.y)).toBeLessThan(60);
  // the dots leave while the bubble still flies
  await expect.poll(stream, { interval: 5 }).not.toBeNull();
  expect(copy()).not.toBeNull();
  const seen = await landing();
  expect(apart(seen.at(-1)!, rectOf(goal))).toBeLessThan(4);
  await expect.poll(stream, { timeout: 3000 }).toBeNull();
});

test('closed_chat_receives_in_the_header', async () => {
  const push = await open();

  push(change('questions', question()));
  const flying = await started();

  expect(flying.textContent).toBe('Soll die Kopfzeile bleiben?');
  expect(apart(rectOf(flying), personAt(timo.id))).toBeLessThan(80);
  const seen = await landing();
  expect(apart(seen.at(-1)!, rectOf(nav(/Chats/).element()))).toBeLessThan(30);
});

test('a_new_order_travels_from_helena_to_the_desk', async () => {
  const push = await open();

  push(change('orders', order()));
  const flying = await started();

  expect(flying.textContent).toBe('Grenzfälle prüfen');
  expect(apart(rectOf(flying), personAt(personOf('cto').id))).toBeLessThan(80);
  const seen = await landing();
  expect(apart(seen.at(-1)!, deskAt(kai.id))).toBeLessThan(4);
});

test('a_finished_order_travels_from_the_desk_into_the_list', async () => {
  const running = order();
  const push = await open({ over: fewTodos });
  push(change('orders', running));
  await started();
  await landing();
  await nav(/To-dos/).click();
  await pause(600);

  push(change('orders', { ...running, state: 'done' }));
  await started();
  const seen = await landing();
  const row = page.getByRole('list', { name: 'To-dos' }).getByText('Grenzfälle prüfen');

  expect(apart(seen[0]!, deskAt(kai.id))).toBeLessThan(80);
  expect(Math.abs(seen.at(-1)!.y - rectOf(row.element().parentElement!).y)).toBeLessThan(40);
});

test('a_row_out_of_sight_sends_the_card_to_the_header', async () => {
  const running = order();
  const push = await open();
  push(change('orders', running));
  await started();
  await landing();
  await nav(/To-dos/).click();
  await pause(600);

  push(change('orders', { ...running, state: 'done' }));
  await started();
  const seen = await landing();

  expect(apart(seen.at(-1)!, rectOf(nav(/To-dos/).element()))).toBeLessThan(30);
});

test('a_question_lands_on_its_card_in_the_open_chat', async () => {
  const push = await open();
  layout.openChat();
  await pause(600);
  const asked = question({ chatId: newest });

  push(change('questions', asked), change('chat', entryFor(asked)));
  await started();
  const card = page.getByRole('heading', { name: asked.text }).element().closest('.asks')!;
  const seen = await landing();

  expect(Math.abs(seen.at(-1)!.x - rectOf(card).x)).toBeLessThan(4);
  expect(Math.abs(seen.at(-1)!.y - rectOf(card).y)).toBeLessThan(20);
});

test('goal_is_usable_before_arrival', async () => {
  const push = await open();
  layout.openChat();
  await pause(600);
  const asked = question({ chatId: newest });

  push(change('questions', asked), change('chat', entryFor(asked)));
  await started();
  const card = page.getByRole('heading', { name: asked.text }).element().closest('.asks')!;
  const yes = [...card.querySelectorAll('button, label')].find(
    (element) => element.textContent?.trim() === 'Ja',
  )!;
  const { x, y } = middle(rectOf(yes));

  expect(Number(getComputedStyle(card).opacity)).toBeLessThan(0.5);
  expect(yes.contains(document.elementFromPoint(x, y))).toBe(true);
  expect(copy()).not.toBeNull();
  await landing();
  await expect.poll(() => Number(getComputedStyle(card).opacity)).toBe(1);
});

test('click_during_a_journey_works', async () => {
  const push = await open();
  push(change('questions', question()));
  await started();

  await nav(/To-dos/).click();

  await expect.element(page.getByRole('heading', { name: 'To-dos' })).toBeVisible();
  const { x, y } = middle(rectOf(copy() ?? document.body));
  expect(document.elementFromPoint(x, y)?.closest('.copy') ?? null).toBeNull();
});

test('closing_the_goal_turns_the_journey', async () => {
  const running = order();
  const push = await open({ over: fewTodos });
  push(change('orders', running));
  await started();
  await landing();
  await nav(/To-dos/).click();
  await pause(600);

  push(change('orders', { ...running, state: 'done' }));
  await started();
  await pause(250);
  const before = rectOf(copy()!);
  layout.closeSheet();
  await frames(1);
  const seen = await landing();

  expect(apart(before, seen[0]!)).toBeLessThan(250);
  expect(apart(seen.at(-1)!, rectOf(nav(/To-dos/).element()))).toBeLessThan(60);
});

test('list_of_fresh_state_starts_no_journeys', async () => {
  await open();
  await quiet();
  expect(stream()).toBeNull();

  const again = pushingSample();
  live.start(again.source);
  await quiet();
});

test('hidden_window_starts_no_journeys', async () => {
  const push = await open();
  vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);

  push(change('orders', order()), change('questions', question()));
  await quiet();
  vi.restoreAllMocks();
  await quiet();
});

test('twenty_events_at_once_stay_calm', async () => {
  const push = await open();
  const many = Array.from({ length: 20 }, (_, index) => order({ number: 40 + index }));

  push(change('orders', ...many), change('questions', question(), question({ number: 41 })));
  await started();
  await pause(600);

  expect(document.querySelectorAll('.copy')).toHaveLength(2);
});

test('motion_off_shows_everything_at_once', async () => {
  const push = await open({ motion: false });
  layout.openChat();
  await pause(100);
  const asked = question({ chatId: newest });

  push(change('questions', asked), change('chat', entryFor(asked)), change('orders', order()));
  await quiet();

  const card = page.getByRole('heading', { name: asked.text }).element().closest('.asks')!;
  expect(Number(getComputedStyle(card).opacity)).toBe(1);
  expect(card.getAnimations()).toHaveLength(0);
});
