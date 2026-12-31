<script lang="ts">
  import { copies, travel } from './flights.svelte.js';
</script>

<div class="flights" aria-hidden="true">
  {#each copies.values() as copy (copy.key)}
    <div class="copy {copy.look}" {@attach travel(copy)}>{copy.text}</div>
  {/each}
</div>

<style>
  .flights {
    position: fixed;
    z-index: var(--layer-flights);
    inset: 0;
    overflow: hidden;
    pointer-events: none;
  }

  .copy {
    position: absolute;
    top: 0;
    left: 0;
    width: max-content;
    max-height: 50%;
    padding: var(--space-8) var(--space-12);
    overflow: hidden;
    border: 1px solid var(--edge);
    border-radius: var(--radius-12);
    background: var(--surface);
    font-size: var(--text-13);
    overflow-wrap: anywhere;
  }

  .bubble {
    padding: var(--bubble);
    border: 0;
    border-bottom-right-radius: var(--radius-4);
    background: var(--near);
    color: var(--void);
    font-size: var(--text-14);
    white-space: pre-wrap;
  }

  /* a card in the air stays small over what one reads */
  .card,
  .tick {
    display: -webkit-box;
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    /* the clamp leaves the padding, a third line would show in it */
    overflow: clip;
    overflow-clip-margin: content-box;
  }

  .tick::before {
    display: inline-block;
    width: var(--box);
    height: var(--box);
    margin-right: var(--space-12);
    border-radius: var(--radius-4);
    background: var(--mid);
    vertical-align: -2px;
    content: '';
  }
</style>
