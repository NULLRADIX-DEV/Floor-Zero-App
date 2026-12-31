<script lang="ts">
  import { untrack } from 'svelte';
  import { SvelteMap } from 'svelte/reactivity';
  import { live } from '../../api/live.svelte';
  import type { MemoryList, MemoryView } from '../../api/types.gen';
  import { appear } from '../../motion/appear';
  import Button from '../../parts/Button.svelte';
  import { loaded } from '../../parts/calls.svelte';
  import { notLoaded } from '../../parts/failures';
  import Field from '../../parts/Field.svelte';
  import { handOver } from '../../parts/focus';
  import GroupTitle from '../../parts/GroupTitle.svelte';
  import List from '../../parts/List.svelte';
  import Loading from '../../parts/Loading.svelte';
  import Say from '../../parts/Say.svelte';
  import MemoryEntry from './MemoryEntry.svelte';

  const searchAfter = 300;

  let words = $state('');
  let adds = $state(false);
  const opener = handOver();
  let addButton: HTMLElement | undefined;

  function closeNew(): void {
    opener.expect();
    adds = false;
  }
  // an entry that is being edited stays, whatever the search finds
  const editing = new SvelteMap<string, MemoryView>();

  const search = loaded(async (): Promise<MemoryList & { words: string }> => {
    const asked = words.trim();
    const answer = await live.call('memory.search', { words: asked, branch: null });
    return { ...answer, words: asked };
  });
  const found = $derived(search.value);

  $effect(() => {
    void live.fresh;
    const asked = words.trim();
    if (asked === '') {
      untrack(() => void search.read());
      return;
    }
    const pause = setTimeout(() => void search.read(), searchAfter);
    return () => clearTimeout(pause);
  });

  const groups = $derived.by(() => {
    const byTitle = new Map<string, MemoryView[]>();
    const entries = found?.entries ?? [];
    const kept = [...editing.values()].filter((one) => !entries.some(({ id }) => id === one.id));
    for (const entry of [...entries, ...kept])
      byTitle.set(entry.branchTitle, [...(byTitle.get(entry.branchTitle) ?? []), entry]);
    return [...byTitle];
  });
</script>

<div class="memory">
  <Field
    type="search"
    label="Suchen"
    hideLabel
    placeholder="Suchen"
    autocomplete="off"
    bind:value={words}
  />

  {#if adds && found}
    <div transition:appear>
      <MemoryEntry
        entry={null}
        branches={found.branches}
        onchanged={search.read}
        onclose={closeNew}
      />
    </div>
  {:else if found}
    <div>
      <Button
        onclick={() => (adds = true)}
        {@attach opener.take}
        {@attach (node) => void (addButton = node as HTMLElement)}
      >
        Neuer Eintrag
      </Button>
    </div>
  {/if}

  {#if search.problem}<Loading problem={notLoaded} onretry={search.read} />{/if}

  {#if !found}
    {#if !search.problem}<Loading />{/if}
  {:else if groups.length === 0}
    <Say
      kind="empty"
      text={found.words ? 'Nichts gefunden.' : 'Hier sammelt das Team, was es sich merken soll.'}
    />
  {:else}
    {#each groups as [title, entries] (title)}
      <section data-group>
        <GroupTitle {title} />
        <List items={entries} key={(entry) => entry.id} label={title}>
          {#snippet row(entry)}
            <MemoryEntry
              {entry}
              branches={found!.branches}
              onchanged={search.read}
              onremoved={() => addButton?.focus()}
              onediting={(isOpen) =>
                isOpen ? editing.set(entry.id, entry) : editing.delete(entry.id)}
            />
          {/snippet}
        </List>
      </section>
    {/each}
  {/if}
</div>

<style>
  .memory {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-20);
  }

  section > :global(h3) {
    padding-bottom: var(--space-8);
  }
</style>
