<script lang="ts">
  import type { PlanCommentView } from '../../api/types.gen';
  import When from '../../parts/When.svelte';

  let { comments, quoted = false }: { comments: readonly PlanCommentView[]; quoted?: boolean } =
    $props();
</script>

<ul>
  {#each comments as comment (`${comment.at}${comment.quote}${comment.text}`)}
    <li>
      {#if quoted}<p class="quote">{comment.quote}</p>{/if}
      <p>{comment.text}</p>
      <p class="meta">Deine Anmerkung · <When at={comment.at} /></p>
    </li>
  {/each}
</ul>

<style>
  ul {
    padding: 0;
    list-style: none;
  }

  ul:not(:empty) {
    margin-bottom: var(--space-8);
  }

  li {
    margin-top: var(--space-8);
    padding-left: var(--space-12);
    border-left: 1px solid var(--mid);
    overflow-wrap: anywhere;
    white-space: pre-line;
  }

  .quote,
  .meta {
    color: var(--mid);
    font-size: var(--text-12);
  }

  .quote {
    display: -webkit-box;
    overflow: hidden;
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 2;
    line-clamp: 2;
  }
</style>
