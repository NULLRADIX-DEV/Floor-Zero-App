<script module lang="ts">
  import type { MenuEntry } from '../../parts/Menu.svelte';
  import type { ViewId } from '../office';
  import { officeControls } from './officeState.svelte';

  const views: readonly (readonly [ViewId, string])[] = [
    ['solid', '3D'],
    ['dots', 'Punkte'],
  ];

  // the same choice inside the folded menu
  export const viewEntries = (): MenuEntry[] =>
    views.map(([id, text]) => ({
      text,
      note: officeControls.view === id ? '✓' : undefined,
      onclick: () => officeControls.choose(id),
    }));
</script>

<div role="group" aria-label="Ansicht">
  {#each views as [id, text] (id)}
    <button
      type="button"
      aria-pressed={officeControls.view === id}
      onclick={() => officeControls.choose(id)}
    >
      {text}
    </button>
  {/each}
</div>

<style>
  div {
    display: flex;
    flex: none;
    gap: 2px;
    padding: 2px;
    border: 1px solid var(--edge);
    border-radius: var(--radius-40);
    background: var(--glass);
  }

  button {
    position: relative;
    min-height: var(--space-24);
    padding: var(--space-4) var(--space-12);
    border-radius: var(--radius-40);
    color: var(--soft);
    font-size: var(--text-13);
    line-height: var(--space-20);
    transition:
      color var(--move-quick) var(--ease),
      background-color var(--move-quick) var(--ease);
  }

  /* to touch as high as every other control */
  button::after {
    position: absolute;
    inset: calc(var(--space-4) * -1) 0;
    content: '';
  }

  button:hover {
    color: var(--near);
  }

  button[aria-pressed='true'] {
    background: var(--near);
    color: var(--void);
    font-weight: 500;
  }
</style>
