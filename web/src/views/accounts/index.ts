import { live } from '../../api/live.svelte';
import type { PanelEntry } from '../../frame/panels';
import Accounts from './Accounts.svelte';

export const panel: PanelEntry = {
  id: 'accounts',
  title: 'Konto',
  order: 7,
  width: 'narrow',
  component: Accounts,
  badge: () =>
    [...live.section('accounts').values()].some(
      ({ warns, stage }) => warns || stage === 'signInNeeded',
    ),
};
