<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import { announce } from '../../frame/announce.svelte';
  import { toHtml } from '../../parts/markdown';
  import Button from '../../parts/Button.svelte';
  import Loading from '../../parts/Loading.svelte';
  import { notLoaded } from '../../parts/failures';
  import Say from '../../parts/Say.svelte';
  import { scrollStop } from '../../parts/scrollStop';
  import type { ChatEntry } from '../../api/types.gen';
  import { chats, inOrder } from './chats.svelte';
  import Entry from './Entry.svelte';
  import { firstName } from './names';
  import { holdPlace } from './place';

  interface Props {
    chat: string;
    isNew: boolean;
    isDirect: boolean;
    name: string;
    unread: boolean;
    writing: boolean;
    covered: boolean;
  }

  let { chat, isNew, isDirect, name, unread, writing, covered }: Props = $props();

  const nearEnd = 24;
  const nearTop = 80;

  let scroller: HTMLElement;
  let height = $state(0);
  let atEnd = $state(true);
  let below = $state(false);
  let focused = $state(document.hasFocus());

  const entries = $derived(chats.entries(chat));
  const loading = $derived(isNew ? 'ready' : chats.state(chat));
  const older = $derived(chats.older(chat));
  const lastOwn = $derived(entries.findLast((entry) => entry.sender === 'ceo')?.id);

  let lastTop = 0;
  // answer: the newest entry that was not written here
  let shown: { chat: string; ids: Set<string>; answer: ChatEntry | undefined } | undefined;
  let place: (() => number) | undefined;
  // where the place itself was last put, that is no scroll of the reader
  let put: number | undefined;
  // the width the place was taken in
  let width: number | undefined;

  function statusOf(entry: ChatEntry): string | undefined {
    if (chats.pending.has(entry.id)) return 'wird gesendet';
    if (entry.id !== lastOwn) return undefined;
    return entry.read ? 'gelesen' : 'gesendet';
  }

  function told({ sender, personId, text }: ChatEntry): string {
    const person = sender === 'person' ? live.section('people').get(personId ?? '') : undefined;
    const page = new DOMParser().parseFromString(toHtml(text.slice(0, 1000)), 'text/html');
    const words = page.body.textContent!.replace(/\s+/g, ' ').trim();
    const short = words.length > 150 ? `${words.slice(0, 150)} …` : words;
    return `Neue Nachricht${person ? ` von ${firstName(person.name)}` : ''}: ${short}`;
  }

  function toEnd(): void {
    scroller.scrollTop = scroller.scrollHeight;
    atEnd = true;
    below = false;
  }

  function hold(): void {
    place = holdPlace(scroller);
    put = undefined;
    width = scroller.clientWidth;
  }

  function keep(): void {
    if (!place) return;
    scroller.scrollTop = place();
    put = scroller.scrollTop;
    width = scroller.clientWidth;
  }

  function scrolled(): void {
    // a last scroll can come after the view is gone
    if (!scroller) return;
    const { scrollTop, scrollHeight, clientHeight } = scroller;
    // the end of a shorter talk may stop it, the place is kept for later
    // another width moves by itself, the observer answers that
    if (scrollTop === put || (width !== undefined && scroller.clientWidth !== width)) return;
    // only going up leaves the end, what grew meanwhile does not
    atEnd = scrollHeight - scrollTop - clientHeight < nearEnd || (atEnd && scrollTop >= lastTop);
    lastTop = scrollTop;
    if (atEnd) below = false;
    hold();
    markRead();
    // what has failed waits for the button
    if (scrollTop < nearTop && older !== 'failed') void chats.loadOlder(chat);
  }

  $effect.pre(() => {
    void entries;
    void chat;
    if (scroller) hold();
  });

  $effect(() => {
    const list = entries;
    const key = chat;
    untrack(() => {
      const known = shown?.chat === key && shown.ids.size ? shown : undefined;
      // older pages and own words are no news, a slightly older answer is
      const appended = known
        ? list.filter(
            (entry) =>
              !known.ids.has(entry.id) && (!known.answer || inOrder(entry, known.answer) > 0),
          )
        : [];
      const arrived = appended.filter((entry) => entry.sender !== 'ceo');
      const sentNow = appended.some((entry) => chats.pending.has(entry.id));

      if (atEnd || sentNow || shown?.chat !== key) toEnd();
      else {
        keep();
        if (arrived.length) below = true;
      }
      // a question is told by the frame, one text for the whole step
      const news = arrived.filter((entry) => entry.kind !== 'question').map(told);
      if (news.length) announce(news.join(' '));
      const answer = list.findLast((entry) => entry.sender !== 'ceo') ?? list.at(-1);
      shown = { chat: key, ids: new Set(list.map((entry) => entry.id)), answer };
      hold();
    });
  });

  // cards and pictures grow after they have come, another width wraps anew
  function follow(content: HTMLElement): () => void {
    const observer = new ResizeObserver(() => {
      if (atEnd) toEnd();
      // at the very top the line about older entries stays in sight
      else if (scroller.scrollTop > 0) keep();
      width = scroller.clientWidth;
    });
    observer.observe(content);
    observer.observe(content.parentElement!);
    return () => observer.disconnect();
  }

  // also called by a press or a scroll, so a mark that failed is tried again
  function markRead(): void {
    const newest = entries.findLast((entry) => entry.sender !== 'ceo');
    const isUnread = unread || entries.some((entry) => entry.sender !== 'ceo' && !entry.read);
    if (newest && isUnread && atEnd && focused && !covered && height > 0)
      untrack(() => void chats.read(chat, newest.id));
  }

  $effect(markRead);
</script>

<svelte:window onfocus={() => (focused = true)} onblur={() => (focused = false)} />

<div class="timeline">
  <div
    class="scroll"
    role="log"
    aria-live="off"
    aria-label="Verlauf"
    bind:this={scroller}
    bind:clientHeight={height}
    onscroll={scrolled}
    onpointerdown={markRead}
    {@attach scrollStop}
  >
    <div class="content" {@attach follow}>
      {#if older === 'failed'}
        <Loading problem={notLoaded} onretry={() => void chats.loadOlder(chat)} />
      {:else if chats.more(chat)}
        <Button tone="plain" busy={older === 'loading'} onclick={() => void chats.loadOlder(chat)}>
          {older === 'loading' ? 'Lädt …' : 'Ältere anzeigen'}
        </Button>
      {/if}
      {#each entries as entry (entry.id)}
        <Entry {entry} status={statusOf(entry)} />
      {/each}
      {#if loading === 'failed'}
        <Loading problem={notLoaded} onretry={() => void chats.load(chat)} />
      {:else if !entries.length && loading === 'loading'}
        <Loading />
      {:else if !entries.length}
        <Say
          kind="empty"
          text={isDirect
            ? `Schreib ${name}, was du wissen willst.`
            : `${name} sucht das Projekt und verteilt die Arbeit.`}
        />
      {/if}
      {#if writing}<p class="writing">{name} schreibt …</p>{/if}
    </div>
  </div>
  {#if below}
    <div class="below"><Button onclick={toEnd}>Neue Nachricht</Button></div>
  {/if}
</div>

<style>
  .timeline {
    display: flex;
    position: relative;
    flex: 1;
    flex-direction: column;
    min-height: 0;
  }

  .scroll {
    position: relative;
    flex: 1;
    min-height: 0;
    overflow: auto;
    overflow-anchor: none;
    overscroll-behavior: contain;
  }

  .scroll:focus-visible {
    outline-offset: -1px;
  }

  .content {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    align-content: start;
    gap: var(--space-20);
    padding: var(--space-24) var(--space-20);
  }

  .writing {
    color: var(--mid);
    font-size: var(--text-13);
  }

  .below {
    position: absolute;
    bottom: var(--space-12);
    left: 50%;
    border-radius: var(--radius-40);
    background: var(--void);
    translate: -50% 0;
  }
</style>
