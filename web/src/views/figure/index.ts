import type { PanelEntry } from '../../frame/panels';
import Figure from './Figure.svelte';

export const panel: PanelEntry = {
  id: 'figure',
  title: 'Figur ändern',
  order: 10,
  width: 'narrow',
  component: Figure,
  quiet: true,
  low: true,
};
