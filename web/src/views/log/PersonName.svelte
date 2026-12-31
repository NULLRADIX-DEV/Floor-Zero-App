<script lang="ts">
  import { layout } from '../../frame/layout.svelte';

  let { id, name }: { id: string | null; name: string } = $props();
</script>

{#if id}
  <button
    title="Gespräch mit {name} öffnen"
    onclick={() => layout.openChat({ kind: 'person', id })}
  >
    {name}
  </button>
{:else}
  <span>{name}</span>
{/if}

<style>
  button,
  span {
    justify-self: start;
    max-width: 100%;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  @container (max-width: 480px) {
    button {
      min-height: var(--control);
      margin-block: calc((1lh - var(--control)) / 2);
    }
  }

  button:hover {
    text-decoration: underline;
    text-underline-offset: 3px;
  }

  button:focus-visible {
    outline-offset: -1px;
  }
</style>
