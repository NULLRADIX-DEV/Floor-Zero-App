<script lang="ts">
  import type { ChatEntry } from '../../../api/types.gen';
  import Button from '../../../parts/Button.svelte';
  import Card from '../../../parts/Card.svelte';
  import { count } from '../../../parts/count';
  import { showPlan } from '../../plans/opened.svelte';
  import { stageWords } from '../../plans/words';

  let { entry }: { entry: ChatEntry } = $props();

  const id = $props.id();
  const plan = $derived(entry.plan!);
</script>

<Card tone="asks">
  <section aria-labelledby="{id}-title">
    <div>
      <h3 id="{id}-title">{plan.title}</h3>
      <p class="caption">
        Plan, Fassung {plan.version} · {count(plan.steps, 'Schritt', 'Schritte')}
      </p>
    </div>
    <p>{plan.stage === 'replaced' ? 'Es gibt eine neue Fassung.' : stageWords[plan.stage]}</p>
    <div><Button onclick={() => showPlan(plan.id)}>Plan ansehen</Button></div>
  </section>
</Card>

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }
</style>
