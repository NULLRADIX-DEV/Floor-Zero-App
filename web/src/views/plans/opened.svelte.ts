import { layout } from '../../frame/layout.svelte';

// The plan another view asks the plans sheet to show
export const asked = $state<{ id: string | null }>({ id: null });

export function showPlan(id: string): void {
  asked.id = id;
  layout.openPanel('plans');
}
