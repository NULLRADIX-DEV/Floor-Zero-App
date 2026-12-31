<script lang="ts">
  import type { ChatView, PersonView } from '../../api/types.gen';
  import { arrows } from '../../parts/arrows';
  import Button from '../../parts/Button.svelte';
  import GroupTitle from '../../parts/GroupTitle.svelte';
  import '../clamp.css';
  import { firstName } from './names';

  interface Props {
    chats: readonly ChatView[];
    people: readonly PersonView[];
    cto: PersonView | undefined;
    selected: string | null;
    onpick: (id: string | null) => void;
  }

  let { chats, people, cto, selected, onpick }: Props = $props();

  const topics = $derived(chats.filter((chat) => chat.kind === 'topic'));
  const others = $derived(people.filter((person) => person.id !== cto?.id));
  const unread = $derived(new Set(chats.filter((chat) => chat.unread).map((chat) => chat.id)));
</script>

{#snippet line(id: string, text: string, note: string | undefined)}
  <li>
    <button aria-current={selected === id || undefined} onclick={() => onpick(id)}>
      <span class="text three-lines" title={text}>{text}</span>
      {#if note}<span class="note">{note}</span>{/if}
      {#if unread.has(id)}
        <span class="dot"></span><span class="unseen">ungelesen</span>
      {/if}
    </button>
  </li>
{/snippet}

<nav aria-label="Themen">
  <Button onclick={() => onpick(null)}>Neues Thema</Button>

  <div class="group"><GroupTitle title={cto ? firstName(cto.name) : 'Helena'} /></div>
  <ul {@attach arrows('li')}>
    {#each topics as chat (chat.id)}
      {@render line(chat.id, chat.title, chat.planPending ? 'Plan offen' : undefined)}
    {:else}
      <li class="none">Noch kein Thema.</li>
    {/each}
  </ul>

  <div class="group"><GroupTitle title="Direkt" /></div>
  <ul {@attach arrows('li')}>
    {#each others as person (person.id)}
      {@render line(person.id, person.name, person.title)}
    {/each}
  </ul>
</nav>

<style>
  nav {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    justify-items: start;
    padding: var(--space-12) var(--space-12) var(--space-24);
  }

  nav > :global(button) {
    margin-left: var(--space-12);
  }

  .group {
    padding: var(--space-24) var(--space-12) var(--space-8);
  }

  ul {
    width: 100%;
    padding: 0;
    list-style: none;
  }

  button {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    column-gap: var(--space-12);
    align-items: center;
    width: 100%;
    padding: var(--space-8) var(--space-12);
    border-radius: var(--radius-6);
    color: var(--soft);
    overflow-wrap: anywhere;
    transition:
      color var(--move-quick) var(--ease),
      background-color var(--move-quick) var(--ease);
  }

  button:hover,
  button[aria-current] {
    background: var(--tint);
    color: var(--near);
  }

  button:focus-visible {
    outline-offset: -1px;
  }

  .text {
    grid-column: 1;
  }

  .note {
    grid-column: 1;
    color: var(--mid);
    font-size: var(--text-12);
  }

  .dot {
    grid-column: 2;
    grid-row: 1;
    width: var(--space-8);
    height: var(--space-8);
    border-radius: 50%;
    background: var(--near);
  }

  .none {
    padding: 0 var(--space-12);
    color: var(--mid);
  }
</style>
