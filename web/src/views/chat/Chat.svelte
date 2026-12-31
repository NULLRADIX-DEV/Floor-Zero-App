<script lang="ts">
  import { onDestroy, tick, untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import { layout, narrowWidth } from '../../frame/layout.svelte';
  import { outbox } from '../../parts/outbox.svelte';
  import Say from '../../parts/Say.svelte';
  import { chats, newChat } from './chats.svelte';
  import Composer from './Composer.svelte';
  import { firstName } from './names';
  import { Talk } from './talk.svelte';
  import Timeline from './Timeline.svelte';
  import Topics from './Topics.svelte';

  const people = $derived(live.section('people'));
  const cto = $derived([...people.values()].find((person) => person.role === 'cto'));
  const all = $derived(
    [...live.section('chats').values()].sort(
      (one, other) => Date.parse(other.lastAt) - Date.parse(one.lastAt),
    ),
  );
  const topics = $derived(all.filter((chat) => chat.kind === 'topic'));

  const talk = new Talk(chats, outbox);
  onDestroy(() => talk.close());
  let listing = $state(false);
  let list: HTMLElement;
  let dropping = $state(false);
  let width = $state(0);
  // the line below failed while another talk was open
  let strandedElsewhere = $state(false);

  // room for the topics beside the talk, otherwise they are the list behind it
  const roomy = $derived(width >= 600);

  $effect.pre(() => {
    const newest = all[0]?.id;
    untrack(() => talk.offer(newest));
  });

  const selected = $derived(talk.selected);

  const chat = $derived(selected === null ? undefined : live.section('chats').get(selected));
  const isDirect = $derived(
    chat ? chat.kind === 'person' : selected !== null && people.has(selected),
  );
  const person = $derived(
    chat ? people.get(chat.personId) : (selected && people.get(selected)) || cto,
  );
  const name = $derived(person ? firstName(person.name) : 'Helena');
  const key = $derived(selected ?? newChat);
  const topic = $derived(chat?.title ?? (selected === null ? 'Neues Thema' : ''));

  function pick(id: string | null): void {
    talk.pick(id);
    listing = false;
  }

  // the frame learns whom the talk is with now
  function choose(id: string | null): void {
    pick(id);
    layout.openChat(id !== null && people.has(id) ? { kind: 'person', id } : null);
  }

  const touched = () => talk.touched();

  $effect.pre(() => {
    const target = layout.chat?.target;
    if (target?.kind !== 'person') return;
    untrack(() => pick(target.id === cto?.id ? (topics[0]?.id ?? null) : target.id));
  });

  $effect.pre(() => {
    const opening = outbox.opening;
    if (opening) untrack(() => talk.follow(opening));
  });

  $effect.pre(() => {
    const stranded = outbox.stranded;
    if (!stranded) return;
    untrack(() => {
      outbox.stranded = undefined;
      chats.adopt(stranded);
      // nobody is pulled out of another talk
      strandedElsewhere = selected !== null;
      if (!strandedElsewhere) listing = false;
    });
  });

  const tellStranded = $derived(
    strandedElsewhere && selected !== null && !!chats.draft(newChat).problem,
  );

  $effect(() => {
    const id = selected;
    void live.fresh;
    if (id !== null) untrack(() => void chats.load(id));
  });

  // only another name may set the head anew, it takes the focus
  const title = $derived(person?.name ?? 'Chat');

  $effect(() => {
    const detail = !roomy && !listing ? { title, back: showList } : null;
    if (width > 0) layout.detail('chat', detail);
  });

  // the talk goes, its topic takes the focus
  async function showList(): Promise<void> {
    listing = true;
    await tick();
    // nothing once the chat is gone
    const topic =
      list?.querySelector<HTMLElement>('[aria-current]') ?? list?.querySelector('button');
    topic?.focus({ preventScroll: true });
  }

  const hasFiles = (event: DragEvent) => event.dataTransfer?.types.includes('Files') ?? false;

  function over(event: DragEvent): void {
    if (!hasFiles(event)) return;
    event.preventDefault();
    dropping = true;
  }

  function left({ currentTarget, relatedTarget }: DragEvent): void {
    if (!(currentTarget as Element).contains(relatedTarget as Node)) dropping = false;
  }

  function drop(event: DragEvent): void {
    if (!hasFiles(event)) return;
    event.preventDefault();
    dropping = false;
    listing = false;
    touched();
    chats.attach(key, event.dataTransfer!.files);
  }
</script>

<!-- Dropping files has the button "Datei anhängen" for the keyboard -->
<!-- svelte-ignore a11y_no_static_element_interactions -->
<div
  class={['chat', { roomy, listing: listing && !roomy }]}
  bind:clientWidth={width}
  onpointerdown={touched}
  onkeydown={touched}
  ondragover={over}
  ondragleave={left}
  ondrop={drop}
>
  {#snippet stranded()}
    <div class="stranded">
      <Say
        kind="trouble"
        text="{chats.draft(newChat).problem} Deine Nachricht an Helena steht bei „Neues Thema“."
        action={{ text: 'Ansehen', onclick: () => pick(null) }}
      />
    </div>
  {/snippet}

  <div class="topics" bind:this={list}>
    <!-- beside the talk the column needs no visible title -->
    {#if listing || roomy}<h2 class={['name', { unseen: roomy }]}>Chats</h2>{/if}
    {#if tellStranded && listing && !roomy}{@render stranded()}{/if}
    <Topics chats={all} people={[...people.values()]} {cto} {selected} onpick={choose} />
  </div>
  <div class="talk">
    <header>
      {#if roomy}<h2>{title}</h2>{/if}
      {#if person}
        <p class="caption doing" title={person.doing}>{person.title} · {person.doing}</p>
      {/if}
      {#if !isDirect}
        <p class="topic" title={topic}>{topic}</p>
      {/if}
    </header>
    <Timeline
      chat={key}
      isNew={selected === null}
      {isDirect}
      {name}
      unread={chat?.unread ?? false}
      writing={chat?.writing ?? false}
      covered={layout.width < narrowWidth && layout.sheet !== null && layout.front === 'sheet'}
    />
    {#if tellStranded && !(listing && !roomy)}{@render stranded()}{/if}
    <Composer
      {key}
      {name}
      working={isDirect && person?.orderId != null}
      {dropping}
      onsent={(from, to) => talk.sent(from, to)}
    />
  </div>
</div>

<style>
  .chat,
  .talk {
    display: flex;
    flex-direction: column;
    height: 100%;
    min-height: 0;
  }

  .topics {
    display: none;
    position: relative;
    height: 100%;
    overflow: auto;
    overscroll-behavior: contain;
  }

  .listing .topics {
    display: block;
  }

  .listing .talk {
    display: none;
  }

  header {
    display: grid;
    gap: var(--space-4);
    padding: 0 var(--space-20) var(--space-16);
    border-bottom: 1px solid var(--line);
    overflow-wrap: anywhere;
  }

  header h2 {
    margin-block: var(--space-4);
  }

  .name {
    padding: 0 var(--space-24);
  }

  .doing {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .topic {
    display: -webkit-box;
    overflow: hidden;
    font-size: var(--text-13);
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 2;
    line-clamp: 2;
  }

  .stranded {
    padding: 0 var(--space-20);
  }

  .topic:empty {
    display: none;
  }

  .roomy {
    flex-direction: row;
  }

  .roomy .topics {
    display: block;
    flex: none;
    width: 260px;
    border-right: 1px solid var(--line);
  }

  .roomy .talk {
    flex: 1;
    min-width: 0;
  }

  .roomy :global(.content),
  .roomy :global(form[data-write]),
  .roomy header {
    padding-inline: var(--space-24);
  }
</style>
