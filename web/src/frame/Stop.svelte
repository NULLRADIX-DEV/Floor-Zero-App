<script lang="ts">
  import { live } from '../api/live.svelte';
  import Ask from '../parts/Ask.svelte';
  import Button from '../parts/Button.svelte';
  import { action } from '../parts/calls.svelte';
  import { failed } from '../parts/failures';
  import Swap from '../parts/Swap.svelte';

  let asking = $state(false);
  let failing = $state(false);
  const stopping = action();
  const standing = $derived([...live.section('alarm').values()].some(({ open }) => open));

  async function stop(): Promise<void> {
    // the title of the question already says what did not happen
    const say = failed('Versuch es noch einmal.');
    failing = !(await stopping.run(() => live.call('alarm.raise', {}), say));
  }
</script>

<Button busy={stopping.busy} disabled={standing} onclick={() => (asking = true)}>
  <Swap texts={['Anhalten', 'Hält an']} shown={stopping.busy ? 1 : 0} />
</Button>

<Ask
  bind:open={asking}
  title="Alles anhalten?"
  text="Alle hören sofort auf, der Stand wird gesichert."
  action="Anhalten"
  onyes={stop}
/>
<Ask
  bind:open={failing}
  title="Nicht angehalten"
  text={stopping.problem ?? ''}
  action="Noch einmal versuchen"
  cancel="Schließen"
  onyes={stop}
/>
