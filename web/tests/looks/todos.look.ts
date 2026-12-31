import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { CallProblem } from '../../src/api/call';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { clock, emptyCompany } from '../../src/sample/company';
import { panel } from '../../src/views/todos';
import { forgetLastClick, setGuard } from '../support/clicks';
import { calm } from '../support/frames';
import { pushingSource } from '../support/todoCompany';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

const widths = [
  ['wide', 1440, 900],
  ['narrow', 390, 844],
] as const;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(clock) });
  setMotion(false);
  setGuard(0);
  forgetLastClick();
});

afterEach(() => {
  layout.close();
  live.stop();
  vi.useRealTimers();
  setGuard(undefined);
});

async function open(width: number, height: number, world = pushingSource()) {
  await page.viewport(width, height);
  live.start(world.source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openPanel('todos');
  await calm();
  return world;
}

const shoot = (name: string) =>
  expect.element(page.elementLocator(document.body)).toMatchScreenshot(name);

test.for(widths)('full_todos_look_the_same %s', async ([name, width, height]) => {
  await open(width, height);
  await shoot(`todos-${name}`);
});

test.for(widths)('empty_todos_look_the_same %s', async ([name, width, height]) => {
  await open(width, height, pushingSource(emptyCompany()));
  await shoot(`todos-empty-${name}`);
});

test.for(widths)('failed_tick_and_stop_look_the_same %s', async ([name, width, height]) => {
  const world = pushingSource();
  world.source.call = () => Promise.reject(new CallProblem('failed'));
  await open(width, height, world);
  const unsaved = ['C:\\work\\shop', 'C:\\work\\docs'];
  world.push('alarm', [{ id: 'alarm', open: true, since: clock, unsaved }]);
  const host = world.company.sections.host[0]!;
  world.push('host', [{ ...host, phase: 'noDatabase', since: clock }]);
  await page.getByRole('checkbox', { name: 'Hilfetext ergänzen abhaken' }).click();
  await expect.element(page.getByText('Nicht gespeichert. Versuch es noch einmal.')).toBeVisible();
  await shoot(`todos-trouble-${name}`);
});

test.for(widths)('loading_todos_look_the_same %s', async ([name, width, height]) => {
  await page.viewport(width, height);
  live.start({ call: () => new Promise(() => {}), follow: () => () => {} });
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openPanel('todos');
  await calm();
  await shoot(`todos-loading-${name}`);
});
