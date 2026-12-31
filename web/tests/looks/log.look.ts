import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import type { LiveSource } from '../../src/api/source';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { emptyCompany, sampleCompany, type Company } from '../../src/sample/company';
import { sampleSource } from '../../src/sample/sampleSource';
import { panel } from '../../src/views/log';
import { forgetLastClick } from '../support/clicks';
import { calm } from '../support/frames';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

const still = (company: Company): Company => ({
  ...company,
  sections: {
    ...company.sections,
    host: company.sections.host.map((view) => ({ ...view, motion: false })),
  },
});

function answering(answer: () => Promise<never>): LiveSource {
  const source = sampleSource(still(sampleCompany()));
  return {
    follow: source.follow,
    call: (name, request) => (name === 'log.page' ? answer() : source.call(name, request)),
  };
}

const states = {
  full: () => sampleSource(still(sampleCompany())),
  empty: () => sampleSource(still(emptyCompany())),
  loading: () => answering(() => new Promise<never>(() => {})),
  trouble: () => answering(() => Promise.reject(new Error('gone'))),
};

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 0, 15, 14, 24) });
  setMotion(false);
  forgetLastClick();
});

afterEach(() => {
  layout.close();
  live.stop();
  vi.useRealTimers();
});

async function open(source: LiveSource, width: number, height: number): Promise<void> {
  await page.viewport(width, height);
  live.start(source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openPanel('log');
  await calm();
}

const sizes = [
  ['wide', 1440, 900],
  ['narrow', 390, 844],
] as const;

test.for(Object.keys(states) as (keyof typeof states)[])('log_looks_the_same %s', async (state) => {
  for (const [name, width, height] of sizes) {
    await open(states[state](), width, height);
    await expect.element(page.getByRole('region', { name: 'Protokoll' })).toBeVisible();
    await expect.soft(page.elementLocator(document.body)).toMatchScreenshot(`log-${state}-${name}`);
    layout.close();
    document.body.innerHTML = '';
  }
});

test.for(sizes)('open_entry_looks_the_same %s', async ([name, width, height]) => {
  await open(states.full(), width, height);
  await page.getByText('Ändert summe.cs', { exact: true }).last().click();
  await expect.element(page.getByText('summe.cs, Zeile 12 bis 18', { exact: false })).toBeVisible();
  await calm();

  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(`log-open-${name}`);
});
