import { tick } from 'svelte';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { panels } from '../../src/frame/panels';
import { setMotion } from '../../src/motion/timing';
import { officeControls } from '../../src/office/ui/officeState.svelte';
import { clock, sampleCompany } from '../../src/sample/company';
import { sampleSource } from '../../src/sample/sampleSource';
import { stageStatus } from '../../src/stage/stageStatus.svelte';
import { fakeOffice } from '../support/fakeOffice';
import { calm, frames } from '../support/frames';

function stillSource() {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({ ...view, motion: false }));
  return sampleSource({ ...company, sections: { ...company.sections, host } });
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(clock) });
  setMotion(false);
});

afterEach(() => {
  layout.close();
  layout.close();
  officeControls.moved({ level: 'overview' });
  stageStatus.told = false;
  live.stop();
  vi.useRealTimers();
});

// an office without a picture, only what lies around it
async function show(width: number, height: number) {
  await page.viewport(width, height);
  live.start(stillSource());
  const fake = fakeOffice();
  await render(App, { panels, office: fake.load });
  await vi.waitFor(() => expect(fake.mount).toHaveBeenCalled());
  return fake;
}

async function shoot(name: string): Promise<void> {
  await tick();
  await calm();
  await frames(3);
  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(name);
}

test.for([
  [1440, 900],
  [1180, 800],
  [820, 1000],
  [390, 844],
] as const)('office_in_the_frame_looks_the_same %s', async ([width, height]) => {
  const fake = await show(width, height);
  fake.tell().ready();
  await shoot(`office-stage-${width}`);
});

test('office_room_looks_the_same', async () => {
  const fake = await show(1440, 900);
  fake.tell().ready();
  officeControls.go({ level: 'room', room: 'dev' });
  await shoot('office-stage-room');
});

test('failed_office_looks_the_same', async () => {
  const fake = await show(1440, 900);
  fake.tell().failed();
  await shoot('office-stage-failed');
});
