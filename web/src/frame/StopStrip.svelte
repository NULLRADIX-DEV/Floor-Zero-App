<script lang="ts">
  import { live } from '../api/live.svelte';
  import { appear } from '../motion/appear';
  import Button from '../parts/Button.svelte';
  import { action } from '../parts/calls.svelte';
  import { clock } from '../parts/clock';
  import { deciding } from '../parts/deciding';
  import { failed, failures } from '../parts/failures';
  import Sign from '../parts/Sign.svelte';
  import { when } from '../parts/when';
  import { announce } from './announce.svelte';

  const alarm = $derived([...live.section('alarm').values()].find(({ open }) => open));
  const since = $derived(
    // another day is a date and brings its own full stop
    alarm?.since
      ? `Alles steht seit ${when(new Date(alarm.since), clock.now).replace(/\.$/, '')}.`
      : 'Alles steht.',
  );

  const releasing = action();
  // it shows up by itself and starts everything again
  const guard = deciding();

  function release(event: MouseEvent): void {
    if (!guard.allows(event)) return;
    void releasing.run(() => live.call('alarm.release', {}), failed(failures.resume));
  }

  const halted = $derived(alarm !== undefined);
  // cleared at the next halt: a failure may arrive after this one has ended
  $effect(() => {
    if (halted) releasing.clear();
  });
  $effect(() => {
    if (alarm) announce(since);
  });
</script>

{#if alarm}
  <div class="box" transition:appear>
    <Sign name="trouble" />
    <div class="words">
      <span>{since}</span>
      {#if alarm.unsaved.length}
        <span class="caption">Nicht gesichert: {alarm.unsaved.join(', ')}</span>
      {/if}
      {#if releasing.problem}<span role="alert">{releasing.problem}</span>{/if}
    </div>
    <span class="release" {@attach guard.watch}>
      <Button tone="strong" busy={releasing.busy} onclick={release} onkeydown={guard.noEnter}>
        Weitermachen
      </Button>
    </span>
  </div>
{/if}

<style>
  .box {
    display: flex;
    align-items: center;
    gap: var(--space-12);
    min-width: 0;
    padding: var(--space-4) var(--space-4) var(--space-4) var(--space-16);
    border: 1px solid var(--edge);
    border-radius: calc(var(--field) / 2);
    background: var(--void);
    font-size: var(--text-13);
    pointer-events: auto;
  }

  .words {
    display: grid;
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .release > :global(.spacebar) {
    padding: var(--space-4) var(--space-12) 0 0;
  }

  @media (max-width: 479px) {
    .box {
      display: grid;
      grid-template-columns: auto minmax(0, 1fr);
      justify-items: start;
      align-self: stretch;
      padding: var(--space-12) var(--space-16);
      border-radius: var(--radius-12);
    }

    .release {
      grid-column: 2;
    }
  }
</style>
