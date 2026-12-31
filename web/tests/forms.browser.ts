import { afterEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import '../src/look/base.css';
import SharedForm from './support/SharedForm.svelte';

const button = (name: string) => page.getByRole('button', { name, exact: true });
const box = (name: string) => button(name).element().getBoundingClientRect();
const outer = vi.fn();
const listen = (event: KeyboardEvent) => void (event.key === 'Escape' && outer());

afterEach(() => {
  removeEventListener('keydown', listen);
  outer.mockReset();
});

test('a_form_has_the_action_first_at_the_left_edge_and_white', async () => {
  await render(SharedForm, { problem: 'Nicht gespeichert.' });
  await button('Ändern').click();

  const field = page.getByRole('textbox').element().parentElement!.getBoundingClientRect();
  expect(box('Speichern').x).toBe(field.x);
  expect(box('Abbrechen').x).toBeGreaterThan(box('Speichern').right);
  expect(box('Abbrechen').y).toBe(box('Speichern').y);
  expect(button('Speichern').element().getAttribute('data-control')).toBe('strong');
  const problem = page.getByRole('alert').element().getBoundingClientRect();
  expect(problem.y).toBeGreaterThan(box('Speichern').bottom);
});

test('escape_closes_only_the_form_and_the_opener_gets_the_focus_back', async () => {
  addEventListener('keydown', listen);
  await render(SharedForm);
  await button('Ändern').click();
  await page.getByRole('textbox').click();

  await userEvent.keyboard('{Escape}');

  await expect.element(button('Ändern')).toHaveFocus();
  expect(outer).not.toHaveBeenCalled();
});

test('cancel_gives_the_focus_back_to_the_opener', async () => {
  await render(SharedForm);
  await button('Ändern').click();

  await button('Abbrechen').click();

  await expect.element(button('Ändern')).toHaveFocus();
});

test('the_sentence_that_replaces_a_button_takes_the_focus', async () => {
  await render(SharedForm);

  await button('Freigeben').click();

  await expect.element(page.getByText('Freigegeben.')).toHaveFocus();
});

test('a_kept_sending_tells_the_fixed_sentence', async () => {
  await render(SharedForm);

  await button('Senden').click();

  await expect.element(page.getByText('Nicht freigegeben. Versuch es noch einmal.')).toBeVisible();
});
