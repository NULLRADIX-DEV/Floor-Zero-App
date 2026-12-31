<script lang="ts">
  import Button from './Button.svelte';
  import Sign from './Sign.svelte';

  interface Props {
    kind: 'empty' | 'trouble';
    text: string;
    action?: { text: string; onclick: () => void };
  }

  let { kind, text, action }: Props = $props();
</script>

<div class={kind}>
  <p role={kind === 'trouble' ? 'alert' : undefined}>
    {#if kind === 'trouble'}<Sign name="trouble" />{/if}
    <span>{text}</span>
  </p>
  {#if action}<Button onclick={action.onclick}>{action.text}</Button>{/if}
</div>

<style>
  div {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    justify-items: start;
    gap: var(--space-12);
    padding: var(--space-12) 0;
  }

  p {
    display: flex;
    gap: var(--space-8);
    max-width: 100%;
    color: var(--soft);
    overflow-wrap: anywhere;
  }

  .trouble p {
    color: var(--near);
  }

  p > :global(svg) {
    height: 1lh;
  }
</style>
