import { afterEach, beforeEach, expect, test } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { emptyCompany } from '../../src/sample/company';
import { sampleSource } from '../../src/sample/sampleSource';
import { panel } from '../../src/views/settings';
import { resetSettings } from '../../src/views/settings/store.svelte';
import { calm } from '../support/frames';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

beforeEach(() => setMotion(false));

afterEach(() => {
  layout.close();
  live.stop();
  resetSettings();
});

test.each([
  ['setup-1440', 1440, 900],
  ['setup-390', 390, 844],
])('%s', async (name, width, height) => {
  await page.viewport(width, height);
  const company = emptyCompany();
  const host = company.sections.host.map((view) => ({ ...view, phase: 'needsSetup' as const }));
  live.start(sampleSource({ ...company, sections: { ...company.sections, host } }));
  await render(App, { panels: [panel], mount: mountPlaceholder });
  setMotion(false);
  const setup = page.getByRole('dialog', { name: 'Einrichtung' });
  await expect.element(setup.getByRole('button', { name: 'Weiter' })).toBeVisible();
  await calm();

  await expect.element(setup).toMatchScreenshot(name);
});
