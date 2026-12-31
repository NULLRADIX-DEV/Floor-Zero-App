import { expect } from 'vitest';
import { page, userEvent } from 'vitest/browser';
import { live } from '../../src/api/live.svelte';
import type { LiveChange } from '../../src/api/types.gen';
import type { Company } from '../../src/sample/company';
import { pushingSample } from './pushing';

export function start(company: Company): { push: (...changes: LiveChange[]) => void } {
  const { source, push } = pushingSample(company);
  live.start(source);
  return { push };
}

// by keyboard, the cells of a row lie over its button
export async function pick(name: RegExp): Promise<void> {
  const row = page.getByRole('button', { name });
  await expect.element(row).toBeVisible();
  (row.element() as HTMLElement).focus();
  await userEvent.keyboard('{Enter}');
}
