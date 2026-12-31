import { expect, test, vi } from 'vitest';
import { page } from 'vitest/browser';
import { place, rectOf as placeOf } from '../src/journeys/places.svelte';
import { timing } from '../src/motion/timing';
import {
  apart,
  change,
  everyJourneyStartsAfresh,
  fewTodos,
  landing,
  nav,
  open,
  order,
  pause,
  question,
  quiet,
  rectOf,
  started,
} from './support/journeys';

everyJourneyStartsAfresh();

function hide(isHidden: boolean): void {
  if (isHidden) vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
  else vi.restoreAllMocks();
  document.dispatchEvent(new Event('visibilitychange'));
}

test('a_journey_that_waited_while_the_window_was_hidden_is_dropped', async () => {
  const push = await open();

  push(change('questions', question()));
  await pause(30);
  hide(true);
  await pause(600);
  hide(false);

  await quiet();
});

test('a_long_question_flies_without_a_cut_line', async () => {
  const push = await open();

  push(change('questions', question({ text: 'Soll die Kopfzeile wirklich bleiben? '.repeat(8) })));
  const style = getComputedStyle(await started());

  // the clamp leaves the padding, a third line would show in it
  expect(style.overflow).toBe('clip');
  expect(style.overflowClipMargin).toBe('content-box');
});

test('a_place_scrolled_away_or_covered_is_not_seen', () => {
  const scroller = document.createElement('div');
  scroller.style.cssText = 'position:fixed;top:100px;left:100px;height:80px;overflow:auto';
  scroller.innerHTML =
    '<div style="height:300px"></div><p>Zeile</p><div style="height:300px"></div>';
  document.body.append(scroller);
  const row = scroller.querySelector('p')!;
  const forget = place('card:edge')(row)!;

  expect(placeOf('card:edge')).toBeNull();
  row.scrollIntoView({ block: 'center' });
  expect(placeOf('card:edge')).not.toBeNull();
  const cover = document.createElement('div');
  cover.style.cssText = 'position:fixed;inset:0;z-index:99';
  document.body.append(cover);
  expect(placeOf('card:edge')).toBeNull();

  forget();
  cover.remove();
  scroller.remove();
});

test('a_person_outside_the_window_starts_no_journey', async () => {
  const push = await open({ where: () => new DOMRect(-200, 300, 30, 60) });

  push(change('questions', question()));

  await quiet();
});

test('the_same_thing_flies_only_once', async () => {
  const push = await open();
  const asked = question();
  push(change('questions', asked));
  await started();
  await landing();

  push(change('questions', { ...asked, state: 'answered' }));
  await pause(100);
  push(change('questions', asked));

  await quiet();
});

test('the_number_in_the_head_turns_over_when_the_card_arrives', async () => {
  const push = await open();

  push(change('questions', question()));
  await started();
  const number = nav(/Chats/).element().querySelector('.count, .dot')!;

  const moves = number
    .getAnimations()
    .flatMap((animation) => (animation.effect as KeyframeEffect).getKeyframes())
    .map((frame) => frame.translate);
  expect(moves).toContain('0px 6px');
});

test('on_a_phone_the_folded_menu_receives', async () => {
  await page.viewport(390, 844);
  const push = await open({ where: () => new DOMRect(40, 300, 30, 60) });

  push(change('questions', question()));
  await started();
  const seen = await landing();

  const menu = page.getByRole('button', { name: /Menü/ }).element();
  expect(apart(seen.at(-1)!, rectOf(menu))).toBeLessThan(30);
});

test('a_card_from_the_edge_stays_in_the_window', async () => {
  await page.viewport(390, 844);
  const push = await open({ where: () => new DOMRect(2, 300, 30, 60) });

  push(change('questions', question()));
  await started();
  const seen = await landing();

  expect(Math.min(...seen.map((at) => at.left))).toBeGreaterThan(-1);
  expect(Math.max(...seen.map((at) => at.right))).toBeLessThan(391);
});

test('a_finished_order_leaves_at_once_when_no_list_is_open', async () => {
  const running = order();
  const push = await open({ over: fewTodos });
  push(change('orders', running));
  await started();
  await landing();

  const told = performance.now();
  push(change('orders', { ...running, state: 'done' }));
  await started();

  expect(performance.now() - told).toBeLessThan(timing().move);
});
