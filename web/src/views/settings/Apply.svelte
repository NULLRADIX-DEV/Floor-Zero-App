<script module lang="ts">
  import { action } from '../../parts/calls.svelte';

  // one for the settings and the account, and it outlives the sheet
  const applying = action();
</script>

<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { appear } from '../../motion/appear';
  import Button from '../../parts/Button.svelte';
  import { failed, failures } from '../../parts/failures';
  import Say from '../../parts/Say.svelte';

  const waits = $derived([...live.section('host').values()][0]?.needsApply);
  const apply = () => applying.run(() => live.call('settings.apply', {}), failed(failures.apply));
</script>

{#if waits}
  <div class="apply" transition:appear>
    <p role="status">Gespeichert. Damit es gilt, hält Floor Zero kurz an und macht dann weiter.</p>
    <Button tone="strong" busy={applying.busy} onclick={apply}>Jetzt anwenden</Button>
    {#if applying.problem}<Say kind="trouble" text={applying.problem} />{/if}
  </div>
{/if}

<style>
  .apply {
    display: flex;
    position: sticky;
    z-index: 1;
    bottom: calc(var(--space-20) * -1);
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-8) var(--space-16);
    margin-bottom: calc(var(--space-20) * -1);
    padding: var(--space-12) 0 var(--space-20);
    border-top: 1px solid var(--edge);
    background: var(--void);
  }

  p {
    flex: 1 1 240px;
  }
</style>
