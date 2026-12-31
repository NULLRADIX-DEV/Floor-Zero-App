<script lang="ts">
  import type { Snippet } from 'svelte';
  import { appear } from '../motion/appear';
  import { glideBelow } from '../motion/glide';
  import Sign from './Sign.svelte';

  interface Props {
    // For a row with controls, otherwise its text is its name
    label?: string;
    // Tracks of the grid, one cell each
    columns?: string;
    stacks?: boolean;
    open?: boolean;
    onclick?: () => void;
    folded?: Snippet;
    children: Snippet;
  }

  let {
    label,
    columns = 'minmax(0, 1fr)',
    stacks = false,
    open = $bindable(false),
    onclick,
    folded,
    children,
  }: Props = $props();

  const id = $props.id();
  let row: HTMLElement;
  const isFolding = $derived(folded !== undefined && onclick === undefined);

  const press = () => {
    if (onclick) onclick();
    else void glideBelow(row, () => (open = !open));
  };

  function pressAnywhere({ target }: MouseEvent): void {
    const isControl = (target as Element).closest('a, button, input, label, textarea, [popover]');
    const selects = getSelection()?.type === 'Range';
    if ((folded || onclick) && !isControl && !selects) press();
  }
</script>

<div class={['row', { stacks }]} bind:this={row}>
  <!-- The button inside does the same for the keyboard -->
  <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
  <div class={['line', { picks: folded || onclick }]} onclick={pressAnywhere}>
    {#if folded || onclick}
      <button
        class="whole"
        aria-label={label}
        aria-labelledby={label ? undefined : `${id}-cells`}
        aria-expanded={isFolding ? open : undefined}
        aria-controls={isFolding && open ? `${id}-folded` : undefined}
        onclick={press}
      ></button>
    {/if}
    <div id="{id}-cells" class="cells" style:--columns={columns}>{@render children()}</div>
    {#if isFolding}<span class={['sign', { open }]}><Sign name="open" /></span>{/if}
  </div>
  {#if folded && open}
    <div id="{id}-folded" class="folded" in:appear>{@render folded()}</div>
  {/if}
</div>

<style>
  .row {
    border-top: 1px solid var(--line);
    container-type: inline-size;
  }

  .line {
    display: flex;
    position: relative;
    gap: var(--space-12);
  }

  .whole {
    position: absolute;
    inset: 0 calc(var(--space-12) * -1);
    border-radius: var(--radius-6);
    transition: background-color var(--move-quick) var(--ease);
  }

  .picks {
    cursor: pointer;
  }

  .line:hover > .whole {
    background: var(--tint);
  }

  .whole:focus-visible {
    outline-offset: -1px;
  }

  .cells {
    display: grid;
    position: relative;
    flex: 1;
    grid-template-columns: var(--columns);
    align-items: start;
    gap: var(--space-4) var(--space-12);
    min-width: 0;
    padding: var(--space-8) 0;
    overflow-wrap: anywhere;
  }

  .cells > :global([data-control]) {
    margin-block: calc((1lh - var(--control)) / 2);
  }

  .cells > :global([data-control='plain']:last-child) {
    justify-self: end;
    max-width: none;
    margin-right: calc(var(--space-16) * -1);
  }

  .cells > :global([data-control='sign']:last-child) {
    justify-self: end;
    margin-right: calc((var(--box) - var(--control)) / 2);
  }

  .sign {
    display: grid;
    height: calc(1lh + var(--space-16));
    place-items: center;
    color: var(--mid);
    transition: rotate var(--move-quick) var(--ease);
  }

  .sign.open {
    rotate: 180deg;
  }

  .folded {
    padding-bottom: var(--space-12);
    overflow-wrap: anywhere;
  }

  @container (max-width: 480px) {
    .stacks .cells {
      grid-template-columns: auto minmax(0, 1fr);
    }

    .stacks .cells > :global(:nth-child(n + 3)) {
      grid-column: 1 / -1;
    }
  }
</style>
