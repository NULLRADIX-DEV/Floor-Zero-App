<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import type { ChangeView, OrderView, PlanView, WorkState } from '../../api/types.gen';
  import Button from '../../parts/Button.svelte';
  import { action, loaded } from '../../parts/calls.svelte';
  import { failed, failures, notLoaded } from '../../parts/failures';
  import { guardLastClick } from '../../parts/guard';
  import List from '../../parts/List.svelte';
  import Loading from '../../parts/Loading.svelte';
  import Part from '../../parts/Part.svelte';
  import Row from '../../parts/Row.svelte';
  import Say from '../../parts/Say.svelte';
  import When from '../../parts/When.svelte';
  import { showPlan } from '../plans/opened.svelte';
  import { stageWords } from '../plans/words';
  import { stateWords } from '../todos/todos';
  import Delivery from './Delivery.svelte';
  import Preview from './Preview.svelte';

  let { id }: { id: string } = $props();

  const closed: readonly WorkState[] = ['done', 'checkedOff', 'cancelled'];

  const detail = loaded(() => live.call('projects.get', { projectId: id }));
  const listed = $derived(live.section('projects').get(id));
  const changed = $derived([live.fresh, listed?.lastChange, listed?.here].join());
  $effect(() => {
    void changed;
    untrack(detail.read);
  });

  const project = $derived(listed ?? detail.value?.project);
  const orders = $derived(
    [...live.section('orders').values()]
      .filter((order) => order.projectId === id && !closed.includes(order.state))
      .sort((one, other) => one.number - other.number),
  );
  const plans = $derived(
    [...live.section('plans').values()].filter(
      (plan) => plan.projectIds.includes(id) && plan.stage !== 'replaced',
    ),
  );

  let pauses = true;
  const pausing = action(() => ({
    key: `pause:${id}`,
    what: `${project!.name} nicht ${pauses ? 'angehalten' : 'fortgesetzt'}`,
  }));
  function pause(paused: boolean): void {
    // the button turns into its opposite, a double click must not undo it
    guardLastClick();
    pauses = paused;
    void pausing.run(
      () => live.call('projects.pause', { projectId: id, paused }),
      failed(paused ? failures.stop : failures.resume),
    );
  }
</script>

{#if project && detail.value}
  {#if detail.problem}<Loading problem={notLoaded} onretry={detail.read} />{/if}
  <div class="state">
    <p>{project.paused ? 'Pausiert' : 'Läuft'}</p>
    <Button busy={pausing.busy} onclick={() => pause(!project.paused)}>
      {project.paused ? 'Fortsetzen' : 'Pausieren'}
    </Button>
  </div>
  {#if pausing.problem}<Say kind="trouble" text={pausing.problem} />{/if}
  {#if !project.here}
    <p class="away">Liegt auf dem anderen Gerät. Aufträge laufen dort.</p>
  {/if}

  <Part title="Offene Aufträge">
    {#snippet children(label)}
      {#if orders.length}
        <List items={orders} key={(order) => order.id} {label}>
          {#snippet row(order: OrderView)}
            <Row columns="minmax(0, 1fr) auto">
              <span>{order.title}</span>
              <small>{stateWords[order.state]}</small>
            </Row>
          {/snippet}
        </List>
      {:else}
        <p class="nothing">Gerade ist nichts offen.</p>
      {/if}
    {/snippet}
  </Part>

  <Part title="Letzte Änderungen">
    {#snippet children(label)}
      {#if detail.value!.lastChanges.length}
        <List items={detail.value!.lastChanges} key={(change) => change.orderNumber} {label}>
          {#snippet row(change: ChangeView)}
            <Row columns="minmax(0, 1fr) auto">
              <span>{change.title}</span>
              <small><When at={change.at} /></small>
            </Row>
          {/snippet}
        </List>
      {:else}
        <p class="nothing">Noch keine Änderung.</p>
      {/if}
    {/snippet}
  </Part>

  {#if plans.length}
    <Part title="Pläne">
      {#snippet children(label)}
        <List items={plans} key={(plan) => plan.id} {label}>
          {#snippet row(plan: PlanView)}
            <Row columns="minmax(0, 1fr) auto" onclick={() => showPlan(plan.id)}>
              <span>{plan.title}</span>
              <small>{stageWords[plan.stage]}</small>
            </Row>
          {/snippet}
        </List>
      {/snippet}
    </Part>
  {/if}

  {#if detail.value.lastPreview}
    <Part title="Letzte Vorschau">
      {#snippet children()}
        <Preview preview={detail.value!.lastPreview!} />
      {/snippet}
    </Part>
  {/if}

  <Part title="Ausliefern">
    {#snippet children()}
      <Delivery projectId={id} delivery={detail.value!.delivery} />
    {/snippet}
  </Part>
{:else}
  <Loading problem={detail.problem && notLoaded} onretry={detail.read} />
{/if}

<style>
  .state {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-12);
  }

  .state > p,
  .away,
  .nothing {
    color: var(--soft);
  }

  .away {
    margin-top: var(--space-8);
  }

  small {
    color: var(--mid);
    font-size: var(--text-12);
    line-height: var(--space-20);
  }
</style>
