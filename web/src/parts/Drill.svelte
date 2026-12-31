<script lang="ts">
  import type { Snippet } from 'svelte';
  import { layout } from '../frame/layout.svelte';
  import { appear } from '../motion/appear';

  interface Props {
    open?: string | null;
    title: (id: string) => string | undefined;
    list: Snippet<[(id: string) => void]>;
    detail: Snippet<[string]>;
  }

  let { open = $bindable(null), title, list, detail }: Props = $props();

  function head(name: string): void {
    layout.detail('sheet', { title: name, back: () => (open = null) });
  }

  // the head learns the row the focus returns to, then the sheet focuses its title
  function show(id: string): void {
    const name = title(id);
    if (name) head(name);
    (document.activeElement as HTMLElement | null)?.blur();
    open = id;
  }

  $effect(() => {
    const name = open === null ? undefined : title(open);
    if (name) head(name);
  });
</script>

<div hidden={open !== null}>{@render list(show)}</div>
{#if open !== null}
  {#key open}
    <div in:appear>{@render detail(open)}</div>
  {/key}
{/if}
