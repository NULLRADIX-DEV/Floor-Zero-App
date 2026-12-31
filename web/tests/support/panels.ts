import type { PanelEntry } from '../../src/frame/panels';
import StandInChat from './StandInChat.svelte';
import StandInSheet from './StandInSheet.svelte';

const view = (id: string, title: string, width: PanelEntry['width']): PanelEntry => ({
  id,
  title,
  order: 0,
  width,
  component: width === 'dock' ? StandInChat : StandInSheet,
});

export const standIns: PanelEntry[] = [
  view('chats', 'Chats', 'dock'),
  { ...view('todos', 'To-dos', 'narrow'), badge: () => 2 },
  view('log', 'Protokoll', 'wide'),
  view('projects', 'Projekte', 'narrow'),
  view('plans', 'Pläne', 'wide'),
  view('memory', 'Memory', 'narrow'),
  { ...view('accounts', 'Konto', 'narrow'), badge: () => true },
  view('settings', 'Einstellungen', 'wide'),
];
