import type { PanelEntry } from '../../frame/panels';
import Memory from './Memory.svelte';

export const panel: PanelEntry = {
  id: 'memory',
  title: 'Memory',
  order: 6,
  width: 'narrow',
  component: Memory,
};
