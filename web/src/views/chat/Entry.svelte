<script lang="ts" module>
  import type { Component } from 'svelte';
  import type { ChatEntry } from '../../api/types.gen';

  const cards = import.meta.glob<Component<{ entry: ChatEntry }>>('./cards/*Card.svelte', {
    eager: true,
    import: 'default',
  });

  const cardFor = (kind: ChatEntry['kind']) =>
    cards[`./cards/${kind[0]!.toUpperCase()}${kind.slice(1)}Card.svelte`];
</script>

<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { place } from '../../journeys/places.svelte';
  import { appear } from '../../motion/appear';
  import Markdown from '../../parts/Markdown.svelte';
  import When from '../../parts/When.svelte';
  import { firstName } from './names';

  let { entry, status }: { entry: ChatEntry; status?: string } = $props();

  const Card = $derived(cardFor(entry.kind));
  const name = $derived.by(() => {
    if (entry.sender !== 'person') return undefined;
    const person = live.section('people').get(entry.personId ?? '');
    return person && firstName(person.name);
  });
</script>

<div class={['entry', entry.sender]} data-entry={entry.id} in:appear>
  {#if name}<p class="meta">{name} · <When at={entry.at} /></p>{/if}
  {#if Card}
    <Card {entry} />
  {:else if entry.sender === 'person'}
    <Markdown text={entry.text} />
  {:else}
    <p class="words" {@attach place(`entry:${entry.id}`)}>{entry.text}</p>
  {/if}
  {#if status}<p class="meta"><When at={entry.at} /> · {status}</p>{/if}
</div>

<style>
  .entry {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-4);
    overflow-wrap: anywhere;
  }

  .ceo {
    justify-items: end;
  }

  .ceo .words {
    max-width: 88%;
    padding: var(--bubble);
    border-radius: var(--radius-12) var(--radius-12) var(--radius-4) var(--radius-12);
    background: var(--near);
    color: var(--void);
  }

  .words {
    white-space: pre-wrap;
  }

  .system {
    color: var(--soft);
    font-size: var(--text-13);
  }

  .meta {
    color: var(--mid);
    font-size: var(--text-11);
  }
</style>
