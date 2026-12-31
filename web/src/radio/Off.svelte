<script lang="ts">
  import { tick } from 'svelte';
  import { live } from '../api/live.svelte';
  import { layout } from '../frame/layout.svelte';
  import { appear } from '../motion/appear';
  import { noRoom } from '../office/ui/room';
  import Button from '../parts/Button.svelte';
  import { radio } from './radio.svelte';

  const name = $derived(
    live
      .section('people')
      .get(radio.heard ?? '')
      ?.name.split(' ')[0],
  );

  async function off(): Promise<void> {
    radio.stop();
    await tick();
    const part = layout.chat && layout.front === 'chat' ? 'chat' : 'sheet';
    document.querySelector<HTMLElement>(`[data-part="${part}"] :is(h2, button)`)?.focus();
  }
</script>

<!-- the bar has no place, sound must still be stopped -->
{#if radio.station && noRoom()}
  <div class="off" transition:appear>
    <span>{name} hört {radio.station.name}</span>
    <Button onclick={off}>Aus</Button>
  </div>
{/if}

<style>
  .off {
    display: flex;
    align-items: center;
    gap: var(--space-12);
    max-width: 100%;
    min-height: var(--field);
    padding: var(--space-4) var(--space-4) var(--space-4) var(--space-16);
    border: 1px solid var(--edge);
    border-radius: var(--radius-40);
    background: var(--void);
    font-size: var(--text-13);
    pointer-events: auto;
  }

  span {
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
  }
</style>
