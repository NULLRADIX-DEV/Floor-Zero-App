<script lang="ts">
  import { live } from '../../api/live.svelte';
  import type { ActivityKind } from '../../api/types.gen';
  import { shift } from '../../motion/shift';
  import GroupTitle from '../../parts/GroupTitle.svelte';
  import When from '../../parts/When.svelte';
  import PersonName from './PersonName.svelte';

  const rank = (activity: ActivityKind) =>
    activity === 'free' ? 2 : activity === 'waiting' ? 1 : 0;

  const id = $props.id();
  const people = $derived(
    [...live.section('people').values()].sort(
      (one, other) => rank(one.activity) - rank(other.activity),
    ),
  );
</script>

{#if people.length}
  <section>
    <GroupTitle {id} title="Gerade jetzt" />
    <ul aria-labelledby={id}>
      {#each people as person (person.id)}
        <li animate:shift class={{ idle: person.activity === 'free' }}>
          <span class="since"><span class="unseen">seit </span><When at={person.since} /></span>
          <PersonName id={person.id} name={person.name} />
          <span class="doing">{person.doing}</span>
        </li>
      {/each}
    </ul>
  </section>
{/if}

<style>
  section {
    display: grid;
    gap: var(--space-8);
  }

  ul {
    display: grid;
    position: relative;
    grid-template-columns: 90px 140px minmax(0, 1fr);
    column-gap: var(--space-12);
    padding: 0;
    list-style: none;
  }

  li {
    display: grid;
    grid-column: 1 / -1;
    grid-template-columns: subgrid;
    padding-block: 2px;
    color: var(--soft);
  }

  li > :global(:nth-child(2)) {
    color: var(--near);
  }

  .since,
  .idle .doing {
    color: var(--mid);
  }

  .since {
    position: relative;
  }

  .doing {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  @container (max-width: 480px) {
    ul {
      grid-template-columns: auto fit-content(40%) minmax(0, 1fr);
    }

    .doing {
      overflow-wrap: anywhere;
      white-space: normal;
    }

    li {
      min-height: var(--control);
      padding-block: calc((var(--control) - 1lh) / 2);
    }

    li > :global(button) {
      align-self: start;
    }
  }
</style>
