import type { PanelEntry } from '../../frame/panels';
import Settings from './Settings.svelte';

export const panel: PanelEntry = {
  id: 'settings',
  title: 'Einstellungen',
  order: 8,
  width: 'wide',
  component: Settings,
};
