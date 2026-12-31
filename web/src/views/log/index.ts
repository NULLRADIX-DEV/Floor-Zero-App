import type { PanelEntry } from '../../frame/panels';
import Log from './Log.svelte';

export const panel: PanelEntry = {
  id: 'log',
  title: 'Protokoll',
  order: 3,
  width: 'wide',
  component: Log,
};
