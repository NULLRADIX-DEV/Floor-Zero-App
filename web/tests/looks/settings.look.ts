import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { sampleSource } from '../../src/sample/sampleSource';
import { panel } from '../../src/views/settings';
import { resetSettings } from '../../src/views/settings/store.svelte';
import { calm } from '../support/frames';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 11, 30, 14, 24) });
  setMotion(false);
});

afterEach(() => {
  layout.close();
  live.stop();
  resetSettings();
  vi.useRealTimers();
});

test.each([
  ['settings-1440', 1440, 900],
  ['settings-390', 390, 844],
])('%s', async (name, width, height) => {
  await page.viewport(width, height);
  live.start(sampleSource());
  await render(App, { panels: [panel], mount: mountPlaceholder });
  setMotion(false);
  layout.openPanel('settings');
  await expect.element(page.getByRole('region', { name: 'Datenbank' })).toBeInTheDocument();
  await calm();

  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(name);
});
