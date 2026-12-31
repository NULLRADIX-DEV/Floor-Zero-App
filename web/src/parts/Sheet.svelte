<script lang="ts">
  import type { Snippet } from 'svelte';
  import { guardLastClick } from './guard';
  import Sign from './Sign.svelte';
  import SignButton from './SignButton.svelte';

  interface Props {
    title: string;
    width?: 'narrow' | 'wide';
    onclose: () => void;
    back?: { text: string; onclick: () => void };
    children: Snippet;
  }

  let { title, width = 'narrow', onclose, back, children }: Props = $props();

  const id = $props.id();
  let sheet: HTMLElement;
  let heading: HTMLElement;

  $effect(() => {
    void title;
    guardLastClick();
    const focused = document.activeElement;
    if (sheet.contains(focused) || focused?.matches('input, textarea')) return;
    heading.focus({ preventScroll: true });
  });
</script>

<section class={width} aria-labelledby={id} bind:this={sheet}>
  <header>
    <div>
      {#if back}
        <button class="back" onclick={back.onclick}><Sign name="back" />{back.text}</button>
      {/if}
      <h2 {id} tabindex="-1" bind:this={heading}>{title}</h2>
    </div>
    <SignButton sign="close" label="Schließen" onclick={onclose} />
  </header>
  <div class="body">{@render children()}</div>
</section>

<style>
  section {
    display: flex;
    flex-direction: column;
    width: var(--sheet);
    max-width: 100%;
    max-height: 100%;
    overflow: hidden;
    border: 1px solid var(--line);
    border-radius: var(--radius-12);
    background: var(--glass);
    transition: width var(--move) var(--ease);
  }

  .wide {
    width: var(--sheet-wide);
  }

  header {
    display: flex;
    align-items: start;
    justify-content: space-between;
    gap: var(--space-12);
    padding: var(--space-12) var(--space-20) var(--space-8);
  }

  header > div {
    min-width: 0;
  }

  header > :global([data-control]) {
    margin-right: calc((var(--box) - var(--control)) / 2);
  }

  .back {
    display: flex;
    align-items: center;
    gap: var(--space-4);
    min-height: var(--control);
    padding: var(--space-4) 0;
    color: var(--soft);
    font-size: var(--text-12);
    overflow-wrap: anywhere;
    transition: color var(--move-quick) var(--ease);
  }

  .back:hover {
    color: var(--near);
  }

  h2 {
    padding: calc((var(--control) - 1lh) / 2) 0;
    overflow-wrap: anywhere;
  }

  .back + h2 {
    padding-top: 0;
  }

  .body {
    position: relative;
    /* the gutter is part of the right padding, so nothing moves when the bar comes */
    padding: 0 var(--space-12) var(--space-20) var(--space-20);
    overflow: auto;
    scrollbar-gutter: stable;
    overscroll-behavior: contain;
  }
</style>
