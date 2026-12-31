<script lang="ts">
  import { tick } from 'svelte';
  import type { PlanCommentView } from '../../api/types.gen';
  import { guardLastClick } from '../../parts/guard';
  import type { Lost } from '../../parts/late';
  import Markdown from '../../parts/Markdown.svelte';
  import Say from '../../parts/Say.svelte';
  import { blocksOf, placeComments, repeats, type Block } from './blocks';
  import CommentField from './CommentField.svelte';
  import Comments from './Comments.svelte';
  import type { Drafts } from './drafts.svelte';

  interface Props {
    title: string;
    markdown: string;
    comments: readonly PlanCommentView[];
    commentable: boolean;
    drafts: Drafts;
    onsave: (block: Block, text: string) => Promise<unknown>;
    // names a failure nobody is there to see
    lost: (block: Block) => Lost;
  }

  let { title, markdown, comments, commentable, drafts, onsave, lost }: Props = $props();

  const buttons: Record<number, HTMLButtonElement> = {};

  const blocks = $derived(blocksOf(markdown));
  const placed = $derived(placeComments(blocks, comments));

  function write(number: number): void {
    guardLastClick();
    drafts.open(number);
  }

  export async function show(number: number): Promise<void> {
    write(number);
    await tick();
    buttons[number]!.closest('.block')!.querySelector('textarea')!.focus();
  }

  async function close(number: number): Promise<void> {
    // until the answer is there the text is neither saved nor to be thrown away
    if (drafts.saving.get(number)?.busy) return;
    delete drafts.texts[number];
    drafts.saving.get(number)?.clear();
    // a save may end after another block was opened
    if (drafts.writing !== number) return;
    guardLastClick();
    drafts.writing = null;
    await tick();
    buttons[number]?.focus({ preventScroll: true });
  }

  async function save(block: Block): Promise<void> {
    const send = (text: string) => onsave(block, text);
    if (await drafts.save(block.number, lost(block), send)) await close(block.number);
  }

  function pressAnywhere(event: MouseEvent, number: number): void {
    const isControl = (event.target as Element).closest('a, button');
    if (commentable && !isControl && getSelection()?.type !== 'Range') write(number);
  }
</script>

{#each blocks as block (block.number)}
  <div class="block" data-block={block.number}>
    {#if !repeats(block, title)}
      <!-- The button does the same for the keyboard -->
      <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
      <div
        class={['text', { picks: commentable }]}
        onclick={(event) => pressAnywhere(event, block.number)}
      >
        {#if commentable}
          <button
            bind:this={buttons[block.number]}
            aria-label="Anmerken: {block.quote.slice(0, 60)}"
            aria-expanded={drafts.writing === block.number}
            onclick={() => write(block.number)}
          ></button>
        {/if}
        <div class="words"><Markdown text={block.source} /></div>
      </div>
    {/if}
    <Comments comments={placed.at.get(block.number) ?? []} />
    {#if drafts.writing === block.number}
      <CommentField
        bind:text={
          () => drafts.texts[block.number] ?? '', (text) => (drafts.texts[block.number] = text)
        }
        busy={drafts.saving.get(block.number)!.busy}
        problem={drafts.saving.get(block.number)!.problem}
        onsave={() => void save(block)}
        onclose={() => close(block.number)}
      />
    {:else if drafts.texts[block.number]?.trim()}
      <Say
        kind={drafts.saving.get(block.number)?.problem ? 'trouble' : 'empty'}
        text={drafts.saving.get(block.number)?.problem ??
          `Angefangen: ${drafts.texts[block.number]}`}
        action={{ text: 'Weiterschreiben', onclick: () => void show(block.number) }}
      />
    {/if}
  </div>
{/each}
{#if placed.earlier.length}
  <div class="earlier">
    <h4>Zu einer früheren Fassung</h4>
    <Comments comments={placed.earlier} quoted />
  </div>
{/if}

<style>
  .block {
    margin-top: var(--space-4);
  }

  .text {
    position: relative;
    padding: var(--space-4) 0;
  }

  .picks {
    cursor: pointer;
  }

  button {
    position: absolute;
    inset: 0 calc(var(--space-8) * -1);
    border-radius: var(--radius-6);
    transition: background-color var(--move-quick) var(--ease);
  }

  .text:hover > button,
  button[aria-expanded='true'] {
    background: var(--tint);
  }

  button:focus-visible {
    outline-offset: -1px;
  }

  .words {
    position: relative;
    pointer-events: none;
  }

  .words :global(:is(a, pre, .wide)) {
    pointer-events: auto;
  }

  .text:not(.picks) > .words {
    pointer-events: auto;
  }

  .earlier {
    margin-top: var(--space-24);
  }

  h4 {
    color: var(--mid);
    font-weight: 500;
    font-size: var(--text-12);
  }
</style>
