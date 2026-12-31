<script lang="ts">
  import { appear } from '../motion/appear';
  import { standsIn } from '../parts/late';
  import Sheet from '../parts/Sheet.svelte';
  import { layout } from './layout.svelte';

  standsIn('sheet');
  const panel = $derived(layout.panel);
  const detail = $derived(layout.details.sheet);
</script>

{#if panel}
  <div
    class={['host', { low: layout.low }]}
    style:height={layout.low ? `${layout.lowHeight}px` : null}
    data-part="sheet"
    style:--strips="{layout.stripSpace}px"
    style:--beside="{layout.dockSpace}px"
    transition:appear
  >
    <Sheet
      title={detail?.title ?? panel.title}
      back={detail && { text: panel.title, onclick: () => layout.stepBack('sheet') }}
      width={panel.width === 'wide' ? 'wide' : 'narrow'}
      onclose={() => layout.closeSheet()}
    >
      {#key panel.id}
        <div in:appear><panel.component /></div>
      {/key}
    </Sheet>
  </div>
{/if}

<style>
  .host {
    position: fixed;
    z-index: var(--layer-sheet);
    top: max(var(--sheet-top), calc(var(--head) + var(--strips) + var(--space-8)));
    right: calc(var(--beside) + var(--margin));
    bottom: var(--foot);
    left: var(--margin);
    pointer-events: none;
  }

  .host > :global(section) {
    pointer-events: auto;
  }

  @media (max-width: 819px) {
    .host {
      top: calc(var(--head) + var(--strips));
      right: 0;
      bottom: 0;
      left: 0;
    }

    .host > :global(section[aria-labelledby]) {
      width: 100%;
      height: 100%;
      background: var(--void);
    }

    .host.low {
      top: auto;
    }

    .low > :global(section[aria-labelledby]) {
      border-width: 1px 0 0;
      border-radius: var(--radius-12) var(--radius-12) 0 0;
    }
  }
</style>
