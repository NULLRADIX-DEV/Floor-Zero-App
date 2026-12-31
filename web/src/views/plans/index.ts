import type { PanelEntry } from '../../frame/panels';
import Plans from './Plans.svelte';

export const panel: PanelEntry = {
  id: 'plans',
  title: 'Pläne',
  order: 5,
  width: 'wide',
  component: Plans,
};
