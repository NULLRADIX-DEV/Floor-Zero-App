<script module lang="ts">
  export interface MenuEntry {
    text: string;
    note?: string;
    disabled?: boolean;
    onclick: () => void;
  }
</script>

<script lang="ts">
  import type { Snippet } from 'svelte';
  import { on } from 'svelte/events';
  import { arrows } from './arrows';
  import Button from './Button.svelte';
  import { closeOnly, guardLastClick } from './guard';
  import SignButton from './SignButton.svelte';

  interface Props {
    label: string;
    entries: readonly MenuEntry[];
    children?: Snippet;
  }

  let { label, entries, children }: Props = $props();

  const id = $props.id();
  let list: HTMLElement;
  let isOpen = $state(false);

  $effect(() => {
    if (!isOpen) return;
    return on(window, 'pointerdown', closeOutside, { capture: true });
  });

  function closeOutside({ target }: Event): void {
    const isOwn = list.contains(target as Element) || trigger().contains(target as Element);
    if (!isOwn) closeOnly();
  }

  const trigger = () => document.querySelector(`[popovertarget="${id}"]`)!;

  function pick({ onclick }: MenuEntry): void {
    list.hidePopover();
    guardLastClick();
    onclick();
  }

  function leave(event: KeyboardEvent): void {
    if (event.key === 'Escape') event.stopPropagation();
    if (event.key === 'Tab') list.hidePopover();
  }

  function toggled({ newState }: ToggleEvent): void {
    isOpen = newState === 'open';
    if (isOpen) list.querySelector<HTMLElement>('button:enabled')?.focus();
  }
</script>

<div
  {id}
  class={{ beside: !children }}
  popover="auto"
  role="menu"
  tabindex="-1"
  aria-label={label}
  bind:this={list}
  onkeydown={leave}
  ontoggle={toggled}
  {@attach arrows(':scope > button:enabled')}
>
  {#each entries as entry (entry.text)}
    <button role="menuitem" tabindex="-1" disabled={entry.disabled} onclick={() => pick(entry)}>
      <span>{entry.text}</span>
      {#if entry.note}<span class="note">{entry.note}</span>{/if}
    </button>
  {/each}
</div>
{#if children}
  <Button tone="plain" aria-haspopup="menu" popovertarget={id} {children} />
{:else}
  <SignButton sign="more" {label} aria-haspopup="menu" popovertarget={id} />
{/if}

<style>
  div {
    inset: auto;
    width: max-content;
    max-width: min(var(--sheet), calc(100vw - var(--margin)));
    margin: var(--space-4) 0;
    padding: var(--space-4);
    border: 1px solid var(--edge);
    border-radius: var(--radius-12);
    background: var(--void);
    color: inherit;
    position-area: bottom span-right;
    position-try-fallbacks:
      flip-block,
      flip-inline,
      flip-block flip-inline;
  }

  .beside {
    position-area: bottom span-left;
  }

  button {
    display: flex;
    justify-content: space-between;
    gap: var(--space-24);
    width: 100%;
    min-height: var(--control);
    padding: var(--space-8) var(--space-12);
    border-radius: var(--radius-6);
    color: var(--soft);
    font-size: var(--text-13);
    line-height: var(--space-20);
    overflow-wrap: anywhere;
    transition:
      color var(--move-quick) var(--ease),
      background-color var(--move-quick) var(--ease);
  }

  button:hover,
  button:focus {
    background: var(--line);
    color: var(--near);
  }

  button:focus-visible {
    outline-offset: -1px;
  }

  button:disabled {
    background: none;
    color: var(--mid);
    cursor: default;
  }

  .note {
    color: var(--mid);
  }
</style>
