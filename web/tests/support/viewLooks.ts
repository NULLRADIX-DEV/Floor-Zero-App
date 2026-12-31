import { afterEach, beforeEach, expect, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import type { LiveSource } from '../../src/api/source';
import { layout } from '../../src/frame/layout.svelte';
import type { PanelEntry } from '../../src/frame/panels';
import { setMotion } from '../../src/motion/timing';
import { clock } from '../../src/sample/company';
import { calm } from './frames';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

export const sizes = [
  [1440, 900],
  [390, 844],
] as const;

export const silentSource: LiveSource = {
  follow: () => () => {},
  call: () => new Promise(() => {}),
};

export function preparePictures(): void {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date(clock) });
    setMotion(false);
  });
  afterEach(() => {
    layout.close();
    live.stop();
    vi.useRealTimers();
  });
}

export async function picture(
  panel: PanelEntry,
  source: LiveSource,
  [width, height]: readonly [number, number],
  name: string,
): Promise<void> {
  await page.viewport(width, height);
  live.start(source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openPanel(panel.id);
  await calm();
  await new Promise((done) => setTimeout(done, 200));
  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(`${name}-${width}`);
}
