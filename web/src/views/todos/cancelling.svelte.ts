import { SvelteMap } from 'svelte/reactivity';
import { live } from '../../api/live.svelte';

// kept beyond the sheet, so no order is cancelled twice
// what is on its way stays, a fresh start of the host forgets only what was answered
const sent = new SvelteMap<string, number | 'onItsWay'>();

export const cancelling = {
  has: (orderId: string) => [live.fresh, 'onItsWay'].includes(sent.get(orderId)!),
  add: (orderId: string) => void sent.set(orderId, 'onItsWay'),
  answered: (orderId: string) => void sent.set(orderId, live.fresh),
  delete: (orderId: string) => void sent.delete(orderId),
};
