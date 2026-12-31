<script lang="ts">
  import Say from './Say.svelte';

  let { problem, onretry }: { problem?: string; onretry?: () => void } = $props();
</script>

{#if problem}
  <Say
    kind="trouble"
    text={problem}
    action={onretry && { text: 'Noch einmal laden', onclick: onretry }}
  />
{:else}
  <Say kind="empty" text="Lädt …" />
{/if}
