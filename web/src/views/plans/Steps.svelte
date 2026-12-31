<script lang="ts">
  import { live } from '../../api/live.svelte';
  import type { PlanStepView } from '../../api/types.gen';
  import { stateWords } from '../todos/todos';

  let { steps, label }: { steps: readonly PlanStepView[]; label: string } = $props();

  const nameOf = (id: string | null) => live.section('people').get(id ?? '')?.name;
</script>

<ol aria-label={label}>
  {#each steps as step (step.position)}
    <li>
      <span class="position number">{step.position}</span>
      <div>
        <p>{step.text}</p>
        <p class="meta">
          {#if nameOf(step.personId)}{nameOf(step.personId)} ·
          {/if}
          <span class={{ now: step.state === 'running' || step.state === 'needsYou' }}>
            {step.state ? stateWords[step.state] : 'Noch offen'}
          </span>
        </p>
        {#if step.deviation}<p class="deviation">Abweichung: {step.deviation}</p>{/if}
      </div>
    </li>
  {/each}
</ol>

<style>
  ol {
    padding: 0;
    list-style: none;
  }

  li {
    display: grid;
    grid-template-columns: var(--space-20) minmax(0, 1fr);
    gap: var(--space-12);
    padding: var(--space-8) 0;
    border-top: 1px solid var(--line);
    overflow-wrap: anywhere;
  }

  .position {
    color: var(--mid);
  }

  .meta {
    color: var(--mid);
    font-size: var(--text-12);
  }

  .now {
    color: var(--near);
  }

  .deviation {
    margin-top: var(--space-4);
    color: var(--soft);
    font-size: var(--text-13);
  }
</style>
