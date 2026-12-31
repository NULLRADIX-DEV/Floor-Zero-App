<script lang="ts">
  import { toHtml } from './markdown';
  import { scrollStop } from './scrollStop';

  let { text }: { text: string } = $props();

  function reachScrollers(node: HTMLElement): () => void {
    const ends = [...node.querySelectorAll<HTMLElement>('pre, .wide')].map(scrollStop);
    return () => ends.forEach((end) => end());
  }
</script>

{#key text}
  <div class="markdown" {@attach reachScrollers}>{@html toHtml(text)}</div>
{/key}

<style>
  .markdown {
    overflow-wrap: anywhere;
  }

  .markdown :global {
    > * + *,
    blockquote > * + * {
      margin-top: var(--space-12);
    }

    li > * + * {
      margin-top: var(--space-4);
    }

    > * + :is(h3, h4, h5, h6) {
      margin-top: var(--space-20);
    }

    > :is(h3, h4, h5, h6) + * {
      margin-top: var(--space-4);
    }

    h3,
    h4,
    h5,
    h6 {
      font-family: inherit;
      font-variation-settings: normal;
      font-weight: 600;
      font-size: var(--text-14);
      letter-spacing: normal;
    }

    ul,
    ol {
      padding-left: var(--space-20);
    }

    :is(li, blockquote)
      :is(li, blockquote)
      :is(li, blockquote)
      :is(li, blockquote)
      :is(li, blockquote)
      :is(li, blockquote)
      :is(ul, ol, blockquote) {
      padding-left: 0;
      border-left: 0;
      list-style-position: inside;
    }

    a {
      unicode-bidi: isolate;
    }

    li + li {
      margin-top: var(--space-4);
    }

    :not(pre) > code {
      padding: 1px var(--space-4);
      border-radius: var(--radius-4);
      background: var(--tint);
    }

    .wide {
      max-width: 100%;
      overflow: auto;
    }

    table {
      border-collapse: collapse;
      font-size: var(--text-13);
      overflow-wrap: normal;
    }

    th,
    td {
      padding: var(--space-8) var(--space-16) var(--space-8) 0;
      border-bottom: 1px solid var(--rule);
      text-align: left;
      vertical-align: top;
    }

    th {
      font-weight: 600;
    }

    .center {
      text-align: center;
    }

    .right {
      text-align: right;
      font-variant-numeric: tabular-nums;
    }

    blockquote {
      padding-left: var(--space-12);
      border-left: 1px solid var(--rule);
    }

    hr {
      border: 0;
      border-top: 1px solid var(--rule);
    }
  }
</style>
