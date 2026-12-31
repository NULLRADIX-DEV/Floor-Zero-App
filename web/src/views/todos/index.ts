import { live } from '../../api/live.svelte';
import type { PanelEntry } from '../../frame/panels';
import Todos from './Todos.svelte';
import { sortTodos } from './todos';

export const panel: PanelEntry = {
  id: 'todos',
  title: 'To-dos',
  order: 2,
  width: 'narrow',
  component: Todos,
  badge: () => sortTodos(live).needsYou.length,
};
