<script lang="ts">
  import { live } from '../../../api/live.svelte';
  import type { ToolsView } from '../../../api/types.gen';
  import Button from '../../../parts/Button.svelte';
  import { failed as told } from '../../../parts/failures';
  import Row from '../../../parts/Row.svelte';
  import { settings } from '../store.svelte';
  import SaveLine from './SaveLine.svelte';
  import Section from './Section.svelte';

  let synced = $state.raw<ToolsView | null>(null);
  let busy = $state(false);
  let failed = $state<string | null>(null);

  const tools = $derived(synced ?? settings.view?.tools);

  async function sync(): Promise<void> {
    busy = true;
    failed = null;
    try {
      synced = await live.call('profile.sync', {});
    } catch (error) {
      failed = told('Nicht abgeglichen. Versuch es noch einmal.')(error);
    } finally {
      busy = false;
    }
  }
</script>

<Section title="Werkzeuge aus deinem Claude">
  {#if tools && !tools.taken.length && !tools.leftOut.length}
    <p class="soft">Noch nichts abgeglichen.</p>
  {:else if tools}
    <div>
      {#each tools.taken as name, index (index)}
        <Row columns="minmax(0, 1fr) auto">
          <span>{name}</span><span class="soft">übernommen</span>
        </Row>
      {/each}
      {#each tools.leftOut as { name, reason }, index (index)}
        <Row>
          <span>{name}</span>
          <span class="soft">Nicht übernommen. {reason}</span>
        </Row>
      {/each}
    </div>
  {/if}
  <SaveLine {failed}>
    <Button {busy} onclick={sync}>Neu abgleichen</Button>
  </SaveLine>
</Section>

<style>
  .soft {
    color: var(--soft);
  }
</style>
