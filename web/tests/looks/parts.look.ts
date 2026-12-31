import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import Gallery from '../../src/gallery/Gallery.svelte';
import { setMotion } from '../../src/motion/timing';
import { calm } from '../support/frames';

const parts = [
  'button',
  'field',
  'list-field',
  'secret-field',
  'check',
  'chips',
  'menu',
  'ask',
  'list',
  'todos',
  'card',
  'markdown',
  'meter',
  'when',
  'say',
  'copy',
  'sheet',
];

const part = (id: string) => page.elementLocator(document.getElementById(id)!);

async function showGallery(width = 1440): Promise<void> {
  await page.viewport(width, 1600);
  await render(Gallery);
  await calm();
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 11, 30, 14, 24) });
  setMotion(false);
});

afterEach(() => {
  vi.useRealTimers();
});

test('every_part_has_a_picture', async () => {
  await showGallery();

  expect([...document.querySelectorAll('section[id]')].map(({ id }) => id)).toEqual(parts);
});

test.for(parts)('part_looks_the_same %s', async (id) => {
  await showGallery();

  await expect.element(part(id)).toMatchScreenshot(id);
});

test.for(['field', 'list', 'card', 'sheet'])('narrow_part_looks_the_same %s', async (id) => {
  await showGallery(360);

  await expect.element(part(id)).toMatchScreenshot(`${id}-narrow`);
});

test('open_menu_looks_the_same', async () => {
  await showGallery();
  await page.getByRole('button', { name: 'Mehr zu Summe einer Spalte' }).click();

  await expect.element(page.getByRole('menu')).toMatchScreenshot('menu-open');
});

test('open_question_looks_the_same', async () => {
  await showGallery();
  await part('ask').getByRole('button').click();

  await expect.element(page.getByRole('alertdialog')).toMatchScreenshot('ask-open');
});
