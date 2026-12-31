import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import { layout } from '../../src/frame/layout.svelte';
import { setMotion } from '../../src/motion/timing';
import { outbox } from '../../src/parts/outbox.svelte';
import { panel } from '../../src/views/chat';
import { chatHost, csv, entry, paul } from '../support/chatHost';
import { setGuard } from '../support/clicks';
import { calm } from '../support/frames';
import { mountPlaceholder } from '../../src/stage/placeholder/mount';

let host: ReturnType<typeof chatHost>;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 0, 15, 14, 24) });
  // one test clicks where the last one did
  setGuard(0);
  host = chatHost();
});

afterEach(() => {
  layout.closeChat();
  layout.wide = false;
  live.stop();
  setGuard(undefined);
  vi.useRealTimers();
});

async function open(width: number, target: string, wide = false) {
  await page.viewport(width, width < 820 ? 844 : 900);
  live.start(host.source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.wide = wide;
  layout.openChat({ kind: 'person', id: target });
  await calm();
  setMotion(false);
  // the ring around the heading would be in every picture
  (document.activeElement as HTMLElement).blur();
}

const chat = () => page.getByRole('complementary', { name: 'Chat' });
const states = [
  ['full', () => {}],
  ['empty', () => (host.answers['chat.page'] = () => ({ entries: [], more: false }))],
  ['loading', () => (host.answers['chat.page'] = () => new Promise(() => {}))],
  ['failed', () => (host.answers['chat.page'] = () => Promise.reject(new Error('gone')))],
] as const;

test.for([1440, 390])('talk_looks_the_same %s', async (width) => {
  await open(width, csv);

  await expect.element(chat()).toMatchScreenshot(`talk-${width}`);
});

test('wide_chat_looks_the_same', async () => {
  await open(1440, paul, true);

  await expect.element(chat()).toMatchScreenshot('wide');
});

test.for(states)('direct_talk_looks_the_same %s', async ([name, prepare]) => {
  prepare();
  await open(1440, paul);

  await expect.element(chat()).toMatchScreenshot(name);
});

test.for([1440, 390])('list_looks_the_same %s', async (width) => {
  await open(width, paul);
  await page.getByRole('button', { name: 'Chats' }).last().click();

  await expect.element(chat()).toMatchScreenshot(`list-${width}`);
});

test('new_topic_with_a_file_looks_the_same', async () => {
  await open(390, paul);
  await page.getByRole('button', { name: 'Chats' }).last().click();
  await page.getByRole('button', { name: 'Neues Thema' }).click();
  await page.getByRole('button', { name: 'Alle Projekte' }).click();
  const data = new DataTransfer();
  data.items.add(new File(['a;b'], 'werte.csv'));
  document
    .querySelector('.chat')!
    .dispatchEvent(new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true }));
  await expect.element(page.getByRole('list', { name: 'Anhänge' })).toBeVisible();

  await expect.element(chat()).toMatchScreenshot('new-topic-390');
});

const long = () =>
  Array.from({ length: 12 }, (_, index) =>
    entry(`long-${index}`, paul, {
      at: new Date(2026, 0, 15, 13, index).toISOString(),
      text: `Nachricht ${index + 1}: ${'ein Satz, der mehrmals umbricht. '.repeat(3)}`,
    }),
  );

const dropFiles = (...names: string[]) => {
  const data = new DataTransfer();
  for (const name of names) data.items.add(new File(['a;b'], name));
  document
    .querySelector('.chat')!
    .dispatchEvent(new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true }));
};

test.for([
  [1440, false],
  [1440, true],
  [390, false],
] as const)('long_talk_looks_the_same %s drawn out %s', async ([width, wide]) => {
  host.answers['chat.page'] = () => ({ entries: long(), more: true });
  await open(width, paul, wide);

  await expect.element(chat()).toMatchScreenshot(`long-${width}${wide ? '-wide' : ''}`);
});

test.for([1440, 390])('failing_talk_looks_the_same %s', async (width) => {
  host.answers['chat.page'] = ({ before }: { before: string | null }) =>
    before === null ? { entries: long(), more: true } : Promise.reject(new Error('gone'));
  await open(width, paul);
  dropFiles('werte.csv', 'eine-sehr-lange-datei-mit-allen-werten-des-jahres.csv');
  await expect.element(page.getByText(/alten Start/).first()).toBeVisible();
  // the scroll asks by itself only where the talk is longer than its room
  document.querySelector('[role="log"]')!.scrollTop = 0;
  await page
    .getByRole('button', { name: 'Ältere anzeigen' })
    .click({ timeout: 500 })
    .catch(() => {});
  await expect.element(page.getByText('Nicht geladen.')).toBeVisible();

  await expect.element(chat()).toMatchScreenshot(`failing-${width}`);
});

test.for([1440, 390])('a_failed_line_from_below_looks_the_same %s', async (width) => {
  await open(width, paul);
  outbox.stranded = { id: 'line', text: 'Von unten', problem: 'Nicht gesendet.' };

  await expect.element(page.getByText(/Deine Nachricht an Helena/)).toBeVisible();
  await expect.element(chat()).toMatchScreenshot(`stranded-${width}`);
});
