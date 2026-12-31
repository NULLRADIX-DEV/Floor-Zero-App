<script lang="ts">
  import { keyLabel, withOffice } from '../../../frame/keys';
  import { stageStatus } from '../../../stage/stageStatus.svelte';
  import Section from './Section.svelte';
</script>

<Section title="Tasten">
  <dl>
    {#each withOffice(stageStatus.officeKeys) as { key, name } (key)}
      <div>
        <dt><kbd>{keyLabel(key)}</kbd></dt>
        <dd>{name}</dd>
      </div>
    {/each}
  </dl>
</Section>

<style>
  dl {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
    gap: var(--space-8) var(--space-16);
    color: var(--soft);
    font-size: var(--text-13);
  }

  dl div {
    display: flex;
    gap: var(--space-8);
    align-items: baseline;
  }

  kbd {
    display: inline-block;
    min-width: var(--space-24);
    border: 1px solid var(--line);
    border-radius: var(--radius-4);
    color: var(--near);
    font: inherit;
    font-size: var(--text-12);
    text-align: center;
  }
</style>
