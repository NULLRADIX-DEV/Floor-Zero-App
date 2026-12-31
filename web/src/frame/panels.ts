import type { Component } from 'svelte';

export interface PanelEntry {
  id: string;
  title: string;
  order: number;
  width: 'narrow' | 'wide' | 'dock';
  component: Component;
  badge?: () => number | boolean; // true shows a dot
  quiet?: boolean; // opened from elsewhere, no button in the head
  low?: boolean; // in a narrow window it leaves the upper part of the office free
}

const views = import.meta.glob<PanelEntry>('../views/*/index.ts', {
  eager: true,
  import: 'panel',
});

export const panels = Object.values(views).sort((one, other) => one.order - other.order);
