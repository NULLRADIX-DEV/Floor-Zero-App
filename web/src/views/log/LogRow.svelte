<script lang="ts">
  import type { LogLine } from '../../api/types.gen';
  import { notLoaded } from '../../parts/failures';
  import Loading from '../../parts/Loading.svelte';
  import Row from '../../parts/Row.svelte';
  import { scrollStop } from '../../parts/scrollStop';
  import When from '../../parts/When.svelte';
  import type { LogBook } from './book.svelte';
  import PersonName from './PersonName.svelte';

  let { line, book }: { line: LogLine; book: LogBook } = $props();

  const full = $derived(book.texts.get(line.id));
  const isOpen = $derived(book.open.has(line.id));

  // the line itself already says its own sentence
  const more = (text: string, detail: string | null) =>
    [text === line.text ? '' : text, detail].filter(Boolean).join('\n\n');
  const news = $derived(typeof full === 'object' ? more(full.text, full.detail) : '');
</script>

<Row
  columns="90px 140px minmax(0, 1fr)"
  stacks
  bind:open={() => isOpen, () => void book.toggle(line.id)}
>
  <span class="at"><When at={line.at} /></span>
  <PersonName id={line.personId} name={line.who} />
  <span class={['text', { near: line.group === 'messages', whole: isOpen }]}>{line.text}</span>
  {#snippet folded()}
    {#if full === 'failed'}
      <Loading problem={notLoaded} onretry={() => void book.read(line.id)} />
    {:else if full && full !== 'loading'}
      {#if news}<pre {@attach scrollStop}>{news}</pre>{/if}
    {:else}
      <Loading />
    {/if}
  {/snippet}
</Row>

<style>
  .at {
    color: var(--mid);
  }

  .text {
    overflow: hidden;
    color: var(--soft);
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .near {
    color: var(--near);
  }

  .whole {
    overflow-wrap: anywhere;
    white-space: normal;
  }

  @container (max-width: 480px) {
    .text {
      overflow-wrap: anywhere;
      white-space: normal;
    }
  }

  pre {
    position: relative;
    max-width: none;
    margin: var(--space-4) calc(var(--space-12) * -1) 0;
    max-height: 240px;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
  }
</style>
