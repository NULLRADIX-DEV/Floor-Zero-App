<script lang="ts">
  import Sign from './Sign.svelte';

  let { id, hint, problem }: { id: string; hint?: string; problem?: string } = $props();
</script>

{#if problem}
  <p {id} class="problem" role="alert"><Sign name="trouble" /><span>{problem}</span></p>
{:else if hint}
  <p {id}>{hint}</p>
{/if}

<style>
  p {
    color: var(--mid);
    font-size: var(--text-12);
    overflow-wrap: anywhere;
  }

  .problem {
    display: flex;
    gap: var(--space-8);
    color: var(--near);
  }

  .problem > :global(svg) {
    height: 1lh;
  }
</style>
