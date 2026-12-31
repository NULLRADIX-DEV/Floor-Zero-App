<script lang="ts">
  import { fromRight, ridesAlong } from '../motion/aside.svelte';
  import Button from '../parts/Button.svelte';
  import { guardLastClick } from '../parts/guard';
  import { standsIn } from '../parts/late';
  import Sign from '../parts/Sign.svelte';
  import SignButton from '../parts/SignButton.svelte';
  import { layout, narrowWidth } from './layout.svelte';

  standsIn('chat');
  const view = $derived(layout.panels.find((panel) => panel.width === 'dock'));
  const detail = $derived(layout.details.chat);

  let heading = $state<HTMLElement>();
  let dock = $state<HTMLElement>();

  const writingField = '[data-write] :is(input:not([type="file"]), textarea)';

  // every opening brings the focus, only a field that stays in sight keeps it
  $effect(() => {
    if (!layout.chat || !dock) return;
    const asked = layout.writeAsked;
    layout.writeAsked = false;
    const focused = document.activeElement;
    if (focused?.matches('input, textarea') && focused.checkVisibility()) return;
    if (asked) dock.querySelector<HTMLElement>(writingField)?.focus({ preventScroll: true });
    if (!dock.contains(document.activeElement)) dock.focus({ preventScroll: true });
  });

  $effect(() => {
    if (!detail || document.activeElement?.matches('input, textarea')) return;
    heading?.focus({ preventScroll: true });
  });

  function back(): void {
    guardLastClick();
    layout.stepBack('chat');
  }
</script>

{#if layout.chat}
  <aside
    class={{ front: layout.front === 'chat' }}
    style:width="{layout.dockWidth}px"
    style:--top="calc(var(--head) + {layout.stripSpace}px)"
    aria-label="Chat"
    tabindex="-1"
    data-part="chat"
    transition:fromRight
    {@attach ridesAlong(() => (layout.width < narrowWidth ? 0 : layout.dockWidth))}
    bind:this={dock}
  >
    <div class="bar">
      {#if detail}
        <span class="back">
          <Button tone="plain" onclick={back}><Sign name="back" />{view?.title}</Button>
        </span>
      {/if}
      {#if layout.canWiden}
        <Button tone="plain" onclick={() => (layout.wide = !layout.wide)}>
          {layout.wide ? 'Kleiner' : 'Größer'}
        </Button>
      {/if}
      <SignButton sign="close" label="Schließen" onclick={() => layout.closeChat()} />
    </div>
    {#if detail}
      <h2 tabindex="-1" bind:this={heading}>{detail.title}</h2>
    {/if}
    <div class="body">
      {#if view}<view.component />{/if}
    </div>
  </aside>
{/if}

<style>
  aside {
    display: flex;
    flex-direction: column;
    position: fixed;
    z-index: var(--layer-dock);
    top: 0;
    right: 0;
    bottom: 0;
    max-width: 100%;
    border-left: 1px solid var(--line);
    background: var(--glass);
    outline: 0;
  }

  /* fills the edge while a narrower dock rides to its place */
  aside::after {
    position: absolute;
    top: 0;
    bottom: 0;
    left: 100%;
    width: var(--dock-wide);
    background: inherit;
    content: '';
  }

  .bar {
    display: flex;
    justify-content: end;
    gap: var(--space-8);
    padding: var(--space-12) var(--space-12) 0;
  }

  .back {
    margin-right: auto;
  }

  .back > :global(button) {
    grid-auto-flow: column;
    align-items: center;
    gap: var(--space-4);
  }

  /* as wide as the name, so its ring is too */
  h2 {
    align-self: start;
    margin: var(--space-4) var(--space-12);
    padding: var(--space-4) var(--space-8);
    overflow-wrap: anywhere;
  }

  .body {
    position: relative;
    flex: 1;
    min-height: 0;
    overflow: auto;
    overscroll-behavior: contain;
  }

  @media (max-width: 819px) {
    aside {
      top: var(--top);
      background: var(--void);
    }

    .front {
      z-index: var(--layer-sheet);
    }
  }
</style>
