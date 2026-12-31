<script lang="ts">
  import { live } from '../api/live.svelte';

  const people = $derived([...live.section('people').values()]);
  const counts = $derived.by(() => {
    const waiting = people.filter((person) => person.activity === 'waiting').length;
    const free = people.filter((person) => person.activity === 'free').length;
    return [
      [people.length - waiting - free, 'arbeitet', 'arbeiten'],
      [waiting, 'wartet', 'warten'],
      [free, 'frei', 'frei'],
    ] as const;
  });
</script>

<!-- nothing read yet is not the same as nobody -->
{#if people.length}
  <dl class="numbers">
    {#each counts as [count, one, many] (many)}
      <div>
        <dd class="number">{count}</dd>
        <dt>{count === 1 ? one : many}</dt>
      </div>
    {/each}
  </dl>
{/if}

<style>
  dl {
    display: flex;
    gap: var(--space-24);
    color: var(--soft);
    font-size: var(--text-12);
    line-height: var(--space-16);
    text-shadow:
      0 0 4px var(--void),
      0 0 8px var(--void);
  }

  div {
    display: flex;
    flex-direction: column;
  }

  dd {
    color: var(--near);
    font-size: var(--text-30);
    line-height: 1.1;
  }
</style>
