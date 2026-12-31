import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { sampleCompany } from '../../src/sample/company';
import { panel } from '../../src/views/plans';
import { calm } from '../support/frames';
import { pick, start } from '../support/runningCompany';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 0, 15, 14, 24) });
  setMotion(false);
});

afterEach(() => {
  layout.closeSheet();
  live.stop();
  vi.useRealTimers();
});

async function open(width: number): Promise<void> {
  await page.viewport(width, width < 500 ? 844 : 900);
  const company = sampleCompany();
  // pictures of a resting page
  company.sections.host = company.sections.host.map((host) => ({ ...host, motion: false }));
  start(company);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openPanel(panel.id);
  await calm();
}

test.for([1440, 390])('plans_look_the_same %s', async (width) => {
  await open(width);

  await expect.element(page.getByRole('region', { name: 'Pläne' })).toMatchScreenshot();
});

test.for([1440, 390])('open_plan_looks_the_same %s', async (width) => {
  await open(width);
  await pick(/Anleitung neu gliedern/);
  await calm();

  await expect
    .element(page.getByRole('region', { name: 'Anleitung neu gliedern' }))
    .toMatchScreenshot();
});
