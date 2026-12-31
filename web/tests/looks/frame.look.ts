import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { sampleCompany } from '../../src/sample/company';
import { brokenSource, sampleSource } from '../../src/sample/sampleSource';
import type { LiveSource } from '../../src/api/source';
import { calm, frames } from '../support/frames';
import { standIns } from '../support/panels';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

function stillSource(): LiveSource {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({ ...view, motion: false }));
  return sampleSource({ ...company, sections: { ...company.sections, host } });
}

async function show(width: number, height: number, source = stillSource()): Promise<void> {
  await page.viewport(width, height);
  live.start(source);
  await render(App, { panels: standIns, mount: mountPlaceholder });
  await calm();
}

async function looks(name: string): Promise<void> {
  await calm();
  await frames(3);
  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(name);
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 0, 15, 14, 24) });
});

afterEach(() => {
  layout.close();
  layout.close();
  live.stop();
  vi.useRealTimers();
});

const sizes = [
  [1440, 900],
  [1180, 800],
  [390, 844],
] as const;

test.for(sizes)('frame_looks_the_same %i', async ([width, height]) => {
  await show(width, height);
  await looks(`frame-${width}`);
});

test.for(sizes)('sheet_looks_the_same %i', async ([width, height]) => {
  await show(width, height);
  layout.openPanel('log');
  await looks(`sheet-${width}`);
});

test.for(sizes)('dock_looks_the_same %i', async ([width, height]) => {
  await show(width, height);
  layout.openPanel('todos');
  layout.openChat();
  await looks(`dock-${width}`);
});

test('strip_looks_the_same', async () => {
  await show(1440, 900, brokenSource());
  await looks('strip-no-database');
});

test.for([
  [1440, 'needsUpdate'],
  [390, 'noDatabase'],
] as const)('strip_of_the_host_looks_the_same %i', async ([width, phase]) => {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({ ...view, phase, motion: false }));
  await show(width, 844, sampleSource({ ...company, sections: { ...company.sections, host } }));
  await looks(`strip-${phase}-${width}`);
});
