<script lang="ts" generics="T">
  import { tick, type Snippet } from 'svelte';
  import { appear } from '../motion/appear';
  import { shift } from '../motion/shift';
  import { arrows } from './arrows';
  import { guardLastClick } from './guard';

  interface Props {
    items: readonly T[];
    key: (item: T) => string | number;
    label?: string;
    row: Snippet<[T]>;
  }

  let { items, key, label, row }: Props = $props();

  let list: HTMLElement | undefined;
  const order = $derived(items.map(key).join());

  $effect(() => {
    void order;
    guardLastClick();
  });

  // A row that moves in the page loses the focus
  $effect.pre(() => {
    void items;
    const focused = document.activeElement as HTMLElement;
    if (!list?.contains(focused)) return;
    void tick().then(() => {
      if (document.activeElement === document.body) focused.focus({ preventScroll: true });
    });
  });
</script>

<ul aria-label={label} bind:this={list} {@attach arrows(':scope > li')}>
  {#each items as item (key(item))}
    <li animate:shift transition:appear>{@render row(item)}</li>
  {/each}
</ul>

<style>
  ul {
    position: relative;
    padding: 0;
    list-style: none;
  }
</style>
