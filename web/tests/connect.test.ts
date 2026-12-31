import { afterEach, expect, test, vi } from 'vitest';
import { reloadOnNewLink, sourceFor } from '../src/connect';
import { stubFetch, stubStorage } from './support/browserGlobals';

afterEach(() => vi.unstubAllGlobals());

test.each(['development', 'production'])('mode_%s_never_starts_the_sample', async (mode) => {
  vi.stubGlobal('location', { hash: '' });
  stubStorage();
  stubFetch(200);

  expect(await sourceFor(mode)).toBeNull();
});

test('mode_sample_needs_no_host', async () => {
  const source = await sourceFor('sample');

  expect((await source!.call('usage.overview', {})).totalUsd).toBeGreaterThan(0);
  expect(source!.label).toBe('Beispielfirma');
});

test('a_new_link_in_the_same_tab_loads_the_page_again', () => {
  const listeners = new Map<string, () => void>();
  const reload = vi.fn();
  vi.stubGlobal('addEventListener', (name: string, listener: () => void) =>
    listeners.set(name, listener),
  );
  vi.stubGlobal('location', { reload });

  reloadOnNewLink();
  listeners.get('hashchange')!();

  expect(reload).toHaveBeenCalled();
});
