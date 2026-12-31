<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { loadedOnStart } from '../../parts/calls.svelte';
  import { notLoaded } from '../../parts/failures';
  import GroupTitle from '../../parts/GroupTitle.svelte';
  import Loading from '../../parts/Loading.svelte';
  import { usd } from '../../parts/usd';

  const usage = loadedOnStart(() => live.call('usage.overview', {}));
</script>

<section aria-labelledby="usage">
  <GroupTitle id="usage" title="Verbrauch der letzten 30 Tage (Rechenwert, keine Rechnung)" />
  {#if usage.value}
    {#if usage.value.orders.length === 0}
      <p class="caption">Noch nichts verbraucht.</p>
    {:else}
      <div>
        <p class="caption">Je Auftrag</p>
        <ul>
          {#each usage.value.orders as row, index (index)}
            <li><span>{row.label}</span><span class="number">{usd(row.costUsd)}</span></li>
          {/each}
        </ul>
      </div>
      <p class="sum">
        <span>Zusammen</span>
        <span class="number">{usd(usage.value.totalUsd)}</span>
      </p>
    {/if}
  {:else}
    <Loading problem={usage.problem && notLoaded} onretry={usage.read} />
  {/if}
</section>

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-16);
    padding-top: var(--space-16);
    border-top: 1px solid var(--line);
  }

  ul {
    padding: 0;
    list-style: none;
  }

  li,
  .sum {
    display: flex;
    justify-content: space-between;
    gap: var(--space-12);
    padding: var(--space-4) 0;
    overflow-wrap: anywhere;
  }

  li > :first-child {
    min-width: 0;
  }

  .number {
    white-space: nowrap;
  }
</style>
