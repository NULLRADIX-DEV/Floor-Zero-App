<script lang="ts">
  import { SvelteMap } from 'svelte/reactivity';
  import { live } from '../../api/live.svelte';
  import type { PlanStage, PlanView } from '../../api/types.gen';
  import { count } from '../../parts/count';
  import '../clamp.css';
  import Drill from '../../parts/Drill.svelte';
  import List from '../../parts/List.svelte';
  import Nothing from '../../parts/Nothing.svelte';
  import Part from '../../parts/Part.svelte';
  import Row from '../../parts/Row.svelte';
  import When from '../../parts/When.svelte';
  import { asked } from './opened.svelte';
  import Plan from './Plan.svelte';

  const groups: readonly { title: string; stages: readonly PlanStage[] }[] = [
    { title: 'Wartet auf dich', stages: ['waitsForYou'] },
    { title: 'In Arbeit', stages: ['returned', 'approved'] },
    { title: 'Fertig', stages: ['finished'] },
  ];

  let open = $state<string | null>(null);
  // another view may ask for a plan while this one is shown
  $effect.pre(() => {
    if (!asked.id) return;
    open = asked.id;
    asked.id = null;
  });

  const titles = new SvelteMap<string, string>();
  const titleOf = (id: string) => live.section('plans').get(id)?.title ?? titles.get(id) ?? 'Plan';

  const plans = $derived(
    [...live.section('plans').values()].sort((one, other) =>
      other.changedAt.localeCompare(one.changedAt),
    ),
  );
  const filled = $derived(
    groups
      .map(({ title, stages }) => ({
        title,
        plans: plans.filter((plan) => stages.includes(plan.stage)),
      }))
      .filter((group) => group.plans.length > 0),
  );
</script>

<Drill bind:open title={titleOf}>
  {#snippet list(show)}
    {#each filled as group (group.title)}
      <Part title={group.title}>
        {#snippet children(label)}
          <List items={group.plans} key={(plan) => plan.id} {label}>
            {#snippet row(plan: PlanView)}
              <Row onclick={() => show(plan.id)} columns="minmax(0, 1fr) auto">
                <span>
                  <span class="three-lines" title={plan.title}>{plan.title}</span>
                  <small>
                    Fassung {plan.version} · {plan.stepsDone} von {count(
                      plan.steps,
                      'Schritt',
                      'Schritten',
                    )}
                  </small>
                </span>
                <small><When at={plan.changedAt} /></small>
              </Row>
            {/snippet}
          </List>
        {/snippet}
      </Part>
    {:else}
      <Nothing
        text="Kein Plan offen. Kreuz im Chat ‚Erst planen' an, wenn du vorher einen sehen willst."
      />
    {/each}
  {/snippet}
  {#snippet detail(id)}
    <Plan {id} onopen={(next) => (open = next)} ontitle={(title) => titles.set(id, title)} />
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
