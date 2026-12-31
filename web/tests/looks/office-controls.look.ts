import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { clock } from '../../src/sample/company';
import Acts from '../../src/office/ui/Acts.svelte';
import Greeting from '../../src/office/ui/Greeting.svelte';
import { officeControls } from '../../src/office/ui/officeState.svelte';
import StreamSwitch from '../../src/office/ui/StreamSwitch.svelte';
import Trail from '../../src/office/ui/Trail.svelte';
import ViewSwitch from '../../src/office/ui/ViewSwitch.svelte';
import { panels } from '../../src/frame/panels';
import { calm } from '../support/frames';
import { pushingSample } from '../support/pushing';

const stage = () => ({
  update() {},
  cover() {},
  look() {},
  where: () => null,
  pause() {},
  destroy() {},
});

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(clock) });
  setMotion(false);
});
afterEach(() => {
  layout.close();
  layout.close();
  officeControls.moved({ level: 'overview' });
  live.stop();
  vi.useRealTimers();
});

// the parts where the app puts them
async function office(width: number, height: number): Promise<void> {
  await page.viewport(width, height);
  live.start(pushingSample().source);
  await render(App, { panels, mount: stage });
  const head = document.querySelector('header .end')!;
  for (const part of [StreamSwitch, ViewSwitch]) {
    const { container } = await render(part);
    // below this the head has no room for them, they are in the menu
    if (width >= 1300) head.prepend(container);
    else container.hidden = true;
  }
  await render(Trail);
  await render(Acts, { onfigure: () => {} });
  await render(Greeting);
  await expect.poll(() => live.section('people').size).toBeGreaterThan(0);
  await calm();
}

const person = () =>
  [...live.section('people').values()].find(({ role }) => role === 'allrounder')!.id;

const shoot = async (name: string) => {
  await calm();
  await new Promise((done) => setTimeout(done, 200));
  await expect.element(page.elementLocator(document.body)).toMatchScreenshot(name);
};

test.for([
  [1440, 900],
  [1180, 800],
  [820, 1000],
  [390, 844],
] as const)('office_controls_look_the_same %s', async ([width, height]) => {
  await office(width, height);
  officeControls.moved({ level: 'room', room: 'dev' });
  await shoot(`office-room-${width}`);

  layout.close();
  layout.close();
  officeControls.viewed('dots');
  officeControls.moved({ level: 'person', person: person() });
  await shoot(`office-person-${width}`);

  officeControls.moved({ level: 'walk' });
  officeControls.meet(person());
  await shoot(`office-walk-${width}`);
  officeControls.viewed('solid');
});
