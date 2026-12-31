import { live } from '../../api/live.svelte';
import type { PanelEntry } from '../../frame/panels';
import Chat from './Chat.svelte';

export const panel: PanelEntry = {
  id: 'chats',
  title: 'Chats',
  order: 1,
  width: 'dock',
  component: Chat,
  badge: () => [...live.section('chats').values()].filter((chat) => chat.unread).length,
};
