<script lang="ts">
  import { appear } from '../../motion/appear';

  let { ready }: { ready: boolean } = $props();
</script>

{#if !ready}
  <div out:appear>
    <p role="status">Das Büro wird aufgebaut</p>
  </div>
{/if}

<style>
  div {
    position: fixed;
    z-index: var(--layer-shade);
    right: 0;
    bottom: var(--space-4);
    left: 0;
    text-align: center;
    pointer-events: none;
  }

  /* the wait stays with motion off, a short start shows nothing */
  p {
    color: var(--mid);
    font-size: var(--text-12);
    line-height: var(--space-16);
    animation: come var(--move) var(--ease) var(--loading-wait) both;
  }

  @keyframes come {
    from {
      opacity: 0;
      visibility: hidden;
    }
  }
</style>
