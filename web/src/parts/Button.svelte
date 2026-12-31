<script lang="ts">
  import type { Snippet } from 'svelte';
  import type { HTMLButtonAttributes, MouseEventHandler } from 'svelte/elements';

  interface Props extends HTMLButtonAttributes {
    tone?: 'strong' | 'quiet' | 'plain';
    busy?: boolean;
    children: Snippet;
  }

  let {
    tone = 'quiet',
    busy = false,
    type = 'button',
    onclick,
    children,
    ...rest
  }: Props = $props();

  const press: MouseEventHandler<HTMLButtonElement> = (event) => {
    if (busy) event.preventDefault();
    else onclick?.(event);
  };
</script>

<button
  {...rest}
  class={tone}
  data-control={tone}
  {type}
  aria-busy={busy || undefined}
  aria-disabled={busy || undefined}
  onclick={press}
>
  {@render children()}
  {#if busy}
    <span class="dots" aria-hidden="true"><i></i><i></i><i></i></span>
  {/if}
</button>

<style>
  button {
    display: inline-grid;
    flex: none;
    max-width: 100%;
    min-height: var(--control);
    padding: var(--space-8) var(--space-16);
    place-content: center;
    position: relative;
    border-radius: calc(var(--field) / 2);
    font-size: var(--text-13);
    line-height: var(--space-20);
    text-align: center;
    overflow-wrap: break-word;
    transition:
      color var(--move-quick) var(--ease),
      background-color var(--move-quick) var(--ease);
  }

  .strong {
    background: var(--near);
    color: var(--void);
    font-weight: 500;
  }

  .strong:hover:enabled {
    background: var(--press);
  }

  .quiet {
    box-shadow: inset 0 0 0 1px var(--edge);
  }

  .quiet:hover:enabled {
    background: var(--line);
  }

  .plain {
    color: var(--soft);
  }

  .plain:hover:enabled {
    color: var(--near);
  }

  button:disabled {
    background: none;
    box-shadow: inset 0 0 0 1px var(--line);
    color: var(--mid);
    cursor: default;
  }

  .plain:disabled {
    box-shadow: none;
  }

  [aria-busy] {
    cursor: progress;
  }

  .dots {
    display: flex;
    position: absolute;
    right: 0;
    bottom: var(--space-4);
    left: 0;
    justify-content: center;
    gap: var(--space-4);
  }

  i {
    width: 2px;
    height: 2px;
    border-radius: 50%;
    background: currentColor;
    animation: breathe var(--move-slow) ease-in-out infinite alternate;
  }

  i:nth-child(2) {
    animation-delay: calc(var(--move-slow) / 3);
  }

  i:nth-child(3) {
    animation-delay: calc(var(--move-slow) / 1.5);
  }

  @keyframes breathe {
    from {
      opacity: 0.25;
    }
  }
</style>
