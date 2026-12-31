import { expect, test } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { Live } from '../src/api/live.svelte';
import Probe from './support/Probe.svelte';
import { ScriptedSource } from './support/scriptedSource';

test('view_that_opens_before_the_first_state_sees_it', async () => {
  const source = new ScriptedSource();
  const live = new Live();
  const view = await render(Probe, { live });
  live.start(source);

  const orders = { name: 'orders', items: [{ id: 'a', title: 'first title' }], removed: [] };
  const host = { name: 'host', items: [{ id: 'host', phase: 'ready' }], removed: [] };
  source.last.batch({ epoch: 'e', seq: 1, fresh: true, changes: [orders, host] });

  await expect.element(view.getByTestId('derived')).toHaveTextContent('1');
  await expect.element(view.getByTestId('size')).toHaveTextContent('1');
  await expect.element(view.getByTestId('one')).toHaveTextContent('ready');
  await expect.element(view.getByRole('listitem')).toHaveTextContent('first title');

  await expect.element(view.getByTestId('loaded')).toHaveTextContent('unread');

  const changed = { name: 'orders', items: [{ id: 'a', title: 'new title' }], removed: [] };
  source.last.batch({ epoch: 'e', seq: 2, fresh: false, changes: [changed] });
  const empty = { name: 'questions', items: [], removed: [] };
  source.last.batch({ epoch: 'e', seq: 3, fresh: false, changes: [empty] });

  await expect.element(view.getByRole('listitem')).toHaveTextContent('new title');
  await expect.element(view.getByTestId('loaded')).toHaveTextContent('loaded');
  live.stop();
});
