import type { PanelEntry } from '../../frame/panels';
import Projects from './Projects.svelte';

export const panel: PanelEntry = {
  id: 'projects',
  title: 'Projekte',
  order: 4,
  width: 'narrow',
  component: Projects,
};
