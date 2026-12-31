<script lang="ts">
  import type { Snippet } from 'svelte';
  import { place, type PlaceKey } from '../journeys/places.svelte';

  interface Props {
    tone: 'mine' | 'other' | 'asks';
    at?: PlaceKey; // where a journey finds it
    children: Snippet;
  }

  let { tone, at, children }: Props = $props();
</script>

<div class={tone} {@attach place(at ?? null)}>{@render children()}</div>

<style>
  div {
    width: fit-content;
    max-width: 88%;
    overflow-wrap: anywhere;
  }

  .mine {
    margin-left: auto;
    padding: var(--bubble);
    border-radius: var(--radius-12) var(--radius-12) var(--radius-4) var(--radius-12);
    background: var(--near);
    color: var(--void);
  }

  .mine :global(:focus-visible) {
    outline-color: currentColor;
  }

  .asks {
    width: auto;
    max-width: none;
    padding: var(--space-16);
    border: 1px solid var(--edge);
    border-radius: var(--radius-12);
  }
</style>
