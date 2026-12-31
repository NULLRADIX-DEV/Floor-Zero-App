import type { PanelEntry } from '../../frame/panels';
import Room from './Room.svelte';

export const panel: PanelEntry = {
  id: 'room',
  title: 'Räume',
  order: 9,
  width: 'narrow',
  component: Room,
  quiet: true,
  low: true,
};
