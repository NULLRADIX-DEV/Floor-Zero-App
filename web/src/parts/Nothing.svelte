<script lang="ts">
  import { live } from '../api/live.svelte';
  import Loading from './Loading.svelte';
  import Say from './Say.svelte';

  // An empty list only means there is nothing once the host has loaded
  let { text, action }: { text: string; action?: { text: string; onclick: () => void } } = $props();

  const isReady = $derived([...live.section('host').values()][0]?.phase === 'ready');
</script>

{#if live.fresh === 0}
  <Loading />
{:else if isReady}
  <Say kind="empty" {text} {action} />
{:else}
  <Say kind="empty" text="Noch nichts geladen." />
{/if}
