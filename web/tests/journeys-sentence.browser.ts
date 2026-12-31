import { expect, test, vi } from 'vitest';
import { page, userEvent } from 'vitest/browser';
import { CallProblem } from '../src/api/call';
import type { LiveSource } from '../src/api/source';
import { layout } from '../src/frame/layout.svelte';
import { frames } from './support/frames';
import { held } from './support/held';
import {
  apart,
  copy,
  everyJourneyStartsAfresh,
  landing,
  open,
  pause,
  quiet,
  rectOf,
  started,
  stream,
} from './support/journeys';

everyJourneyStartsAfresh();

const words = 'Bitte auch die Tests';
const field = () => page.getByRole('textbox', { name: /Nachricht an/ });
const entry = () =>
  page
    .getByText(words, { exact: true })
    .elements()
    .find((element) => element.closest('[data-entry]'));

async function write(): Promise<void> {
  await expect.element(field()).toBeVisible();
  await field().fill(words);
  await userEvent.keyboard('{Enter}');
}

// a host that takes a sentence only when told to
function slowHost() {
  const answer = held<void>();
  const host =
    (call: LiveSource['call']): LiveSource['call'] =>
    async (name, request) => {
      if (name === 'chat.say') await answer.promise;
      return call(name, request);
    };
  return { host, take: () => answer.give() };
}

function hide(isHidden: boolean): void {
  if (isHidden) vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
  else vi.restoreAllMocks();
  document.dispatchEvent(new Event('visibilitychange'));
}

test('a_refused_sentence_never_flies', async () => {
  await open({
    host: (call) => async (name, request) => {
      if (name !== 'chat.say') return call(name, request);
      await pause(200);
      throw new CallProblem('refused', 'Heute nicht.');
    },
  });

  await write();

  await quiet(2500);
  expect(stream()).toBeNull();
  await expect.element(field()).toHaveValue(words);
});

test('a_sentence_waits_in_the_line_until_the_host_takes_it', async () => {
  const { host, take } = slowHost();
  await open({ host });

  await write();
  await quiet(2500);
  await expect.element(field()).toHaveAttribute('placeholder', `wird gesendet · ${words}`);
  expect(stream()).toBeNull();

  take();
  const flying = await started();
  expect(flying.textContent).toBe(words);
  const seen = await landing();
  expect(apart(seen.at(-1)!, rectOf(entry()!))).toBeLessThan(4);
});

test('a_sentence_standing_in_the_chat_only_sends_its_dots_once_taken', async () => {
  const { host, take } = slowHost();
  await open({ host });
  layout.openChat();
  await pause(600);

  await write();
  await quiet(1200);
  await expect.element(page.getByText(/wird gesendet/)).toBeVisible();
  expect(stream()).toBeNull();

  take();
  await expect.poll(stream, { interval: 5 }).not.toBeNull();
  await quiet(300);
  expect(Number(getComputedStyle(entry()!).opacity)).toBe(1);
});

test('a_sentence_of_the_line_arrives_in_the_talk_with_helena', async () => {
  await open();

  await write();
  await started();
  const seen = await landing();

  await expect.element(page.getByRole('heading', { name: 'Helena Voss' })).toBeVisible();
  expect(apart(seen.at(-1)!, rectOf(entry()!))).toBeLessThan(4);
  await pause(600);
  expect(entry()).toBeDefined();
});

test('what_waited_in_a_hidden_window_is_never_told', async () => {
  const { host, take } = slowHost();
  await open({ host });

  await write();
  hide(true);
  await pause(100);
  hide(false);
  take();

  await quiet(1500);
  expect(stream()).toBeNull();
});

test('closing_the_chat_turns_the_bubble_without_shooting_off', async () => {
  await open();
  layout.openChat();
  await pause(600);
  await write();
  await started();
  await pause(150);

  layout.closeChat();
  let fastest = 0;
  let last = { place: rectOf(copy()!), time: Number(document.timeline.currentTime) };
  while (copy()) {
    await frames(1);
    if (!copy()) break;
    const now = { place: rectOf(copy()!), time: Number(document.timeline.currentTime) };
    if (now.time > last.time)
      fastest = Math.max(fastest, apart(now.place, last.place) / (now.time - last.time));
    last = now;
  }

  // pixels in a millisecond
  expect(fastest).toBeLessThan(5);
});
