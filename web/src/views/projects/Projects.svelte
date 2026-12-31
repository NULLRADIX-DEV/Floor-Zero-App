<script lang="ts">
  import { live } from '../../api/live.svelte';
  import type { ProjectView } from '../../api/types.gen';
  import { layout } from '../../frame/layout.svelte';
  import { count } from '../../parts/count';
  import Drill from '../../parts/Drill.svelte';
  import List from '../../parts/List.svelte';
  import Nothing from '../../parts/Nothing.svelte';
  import Row from '../../parts/Row.svelte';
  import When from '../../parts/When.svelte';
  import Project from './Project.svelte';

  const projects = $derived(
    [...live.section('projects').values()].sort((one, other) => one.name.localeCompare(other.name)),
  );
</script>

<Drill title={(id) => live.section('projects').get(id)?.name}>
  {#snippet list(show)}
    {#if projects.length}
      <List items={projects} key={(project) => project.id} label="Projekte">
        {#snippet row(project: ProjectView)}
          <Row onclick={() => show(project.id)} columns="minmax(0, 1fr) auto">
            <span>
              {project.name}
              <small>
                {count(project.openOrders, 'offener Auftrag', 'offene Aufträge')}
                {#if project.lastChange}· <When at={project.lastChange} />{/if}
              </small>
            </span>
            <small>{project.paused ? 'Pausiert' : ''}</small>
          </Row>
        {/snippet}
      </List>
    {:else}
      <Nothing
        text="Hier stehen deine Projekte, sobald Floor Zero deine Projektordner kennt."
        action={{ text: 'Ordner eintragen', onclick: () => layout.openPanel('settings') }}
      />
    {/if}
  {/snippet}
  {#snippet detail(id)}
    <Project {id} />
  {/snippet}
</Drill>

<style>
  small {
    display: block;
    color: var(--mid);
    font-size: var(--text-12);
    line-height: var(--space-20);
  }
</style>
