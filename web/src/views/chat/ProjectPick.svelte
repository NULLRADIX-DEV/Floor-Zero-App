<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { appear } from '../../motion/appear';
  import Button from '../../parts/Button.svelte';
  import Chips from '../../parts/Chips.svelte';

  let { chosen = $bindable() }: { chosen: string[] } = $props();

  let open = $state(false);

  const projects = $derived([...live.section('projects').values()]);
  const names = $derived(
    projects.filter((project) => chosen.includes(project.id)).map((project) => project.name),
  );
</script>

{#if projects.length}
  <Button tone="plain" aria-expanded={open} onclick={() => (open = !open)}>
    {names.join(', ') || 'Alle Projekte'}
  </Button>
  {#if open}
    <div in:appear>
      <Chips
        label="Projekte, ohne Auswahl gelten alle"
        hideLabel
        options={projects.map((project) => ({ value: project.id, text: project.name }))}
        bind:chosen
      />
    </div>
  {/if}
{/if}

<style>
  div {
    order: 1;
    width: 100%;
  }
</style>
