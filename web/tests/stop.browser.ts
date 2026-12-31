import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import { clock } from '../src/sample/company';
import { brokenSource } from '../src/sample/sampleSource';
import Strip from '../src/frame/Strip.svelte';
import Stop from '../src/frame/Stop.svelte';
import StopStrip from '../src/frame/StopStrip.svelte';
import { setMotion } from '../src/motion/timing';
import '../src/look/base.css';
import { forgetLastClick, setGuard } from './support/clicks';
import { calm } from './support/frames';
import { held } from './support/held';
import { pushingSource } from './support/todoCompany';

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(clock) });
  setMotion(false);
  setGuard(0);
  forgetLastClick();
});

afterEach(() => {
  live.stop();
  vi.useRealTimers();
  setGuard(undefined);
});

const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const dialog = () => page.getByRole('alertdialog');
const confirm = () => dialog().getByRole('button', { name: 'Anhalten', exact: true });
const alarm = (unsaved: string[] = []) => ({ id: 'alarm', open: true, since: clock, unsaved });

test('stop_works_without_a_database', async () => {
  const source = brokenSource();
  const call = vi.spyOn(source, 'call');
  live.start(source);
  await render(Stop);

  await button('Anhalten').click();
  await confirm().click();

  expect(call).toHaveBeenCalledExactlyOnceWith('alarm.raise', {});
  await expect.element(dialog()).not.toBeInTheDocument();
});

test('stop_asks_once_and_shows_since_when', async () => {
  const world = pushingSource();
  let finish = () => {};
  world.source.call = vi.fn(() => new Promise<never>((done) => (finish = () => done({} as never))));
  live.start(world.source);
  await render(Stop);
  await render(StopStrip);
  await calm();
  await expect.element(page.getByText(/Alles steht/)).not.toBeInTheDocument();

  await button('Anhalten').click();
  await expect
    .element(page.getByText('Alle hören sofort auf, der Stand wird gesichert.'))
    .toBeVisible();
  expect(world.source.call).not.toHaveBeenCalled();
  await confirm().click();

  await expect.element(button('Hält an')).toHaveAttribute('aria-busy', 'true');
  finish();
  await expect.element(button('Anhalten')).toBeVisible();
  world.push('alarm', [alarm()]);

  await expect.element(page.getByText('Alles steht seit 14:24.')).toBeVisible();
  expect(world.source.call).toHaveBeenCalledOnce();
});

test('unsaved_folders_are_named', async () => {
  const world = pushingSource();
  const call = vi.spyOn(world.source, 'call');
  live.start(world.source);
  await render(StopStrip);
  await calm();

  world.push('alarm', [alarm(['C:\\work\\shop', 'C:\\work\\docs'])]);

  await expect
    .element(page.getByText('Nicht gesichert: C:\\work\\shop, C:\\work\\docs'))
    .toBeVisible();
  await button('Weitermachen').click();
  expect(call).toHaveBeenCalledWith('alarm.release', {});
});

test('a_stop_that_fails_is_said_and_can_be_repeated', async () => {
  const world = pushingSource();
  world.source.call = vi.fn(() => Promise.reject(new CallProblem('offline')));
  live.start(world.source);
  await render(Stop);

  await button('Anhalten').click();
  await confirm().click();

  await expect.element(page.getByText('Floor Zero ist gerade nicht erreichbar.')).toBeVisible();
  await button('Noch einmal versuchen').click();
  expect(world.source.call).toHaveBeenCalledTimes(2);
});

test('the_halt_and_a_trouble_show_one_below_the_other', async () => {
  const world = pushingSource();
  live.start(world.source);
  await render(Strip);
  await calm();

  world.push('alarm', [alarm()]);
  world.push('host', [
    { id: 'host', phase: 'blocked', message: 'Bitte aktualisieren.', since: clock, motion: false },
  ]);

  const halt = page.getByText('Alles steht seit 14:24.');
  const trouble = page.getByText('Bitte aktualisieren.');
  await expect.element(halt).toBeVisible();
  await expect.element(trouble).toBeVisible();
  expect(trouble.element().getBoundingClientRect().top).toBeGreaterThan(
    halt.element().getBoundingClientRect().bottom,
  );
});

test('going_on_waits_until_it_was_seen', async () => {
  setGuard(60_000);
  const world = pushingSource();
  const call = vi.spyOn(world.source, 'call');
  live.start(world.source);
  await render(StopStrip);
  await calm();

  world.push('alarm', [alarm()]);
  await button('Weitermachen').click();

  expect(call).not.toHaveBeenCalled();
});

test('nothing_left_to_stop_while_all_stands', async () => {
  const world = pushingSource();
  live.start(world.source);
  await render(Stop);
  await calm();
  await expect.element(button('Anhalten')).toBeEnabled();

  world.push('alarm', [alarm()]);

  await expect.element(button('Anhalten')).toBeDisabled();
});

async function halted(call: () => Promise<never>) {
  const world = pushingSource();
  world.source.call = vi.fn(call);
  live.start(world.source);
  await render(StopStrip);
  await calm();
  world.push('alarm', [alarm()]);
  await expect.element(button('Weitermachen')).toBeVisible();
  return world;
}

test('a_failed_going_on_is_said', async () => {
  await halted(() => Promise.reject(new CallProblem('offline')));
  await button('Weitermachen').click();

  await expect
    .element(page.getByRole('alert'))
    .toMatchTextContent('Floor Zero ist gerade nicht erreichbar.');
});

test('enter_does_not_release_the_halt', async () => {
  const world = await halted(() => Promise.resolve({} as never));
  (button('Weitermachen').element() as HTMLElement).focus();
  await userEvent.keyboard('{Enter}');

  expect(world.source.call).not.toHaveBeenCalled();
});

test('the_next_halt_opens_without_an_old_problem', async () => {
  const answer = held<never>();
  const world = await halted(() => answer.promise);
  await button('Weitermachen').click();
  world.push('alarm', [{ ...alarm(), open: false }]);
  await expect.element(page.getByText(/Alles steht/)).not.toBeInTheDocument();
  answer.fail(new CallProblem('offline'));
  await calm();

  world.push('alarm', [alarm()]);

  await expect.element(page.getByText(/Alles steht/)).toBeVisible();
  await expect.element(page.getByRole('alert')).not.toBeInTheDocument();
});
