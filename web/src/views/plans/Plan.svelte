<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import Button from '../../parts/Button.svelte';
  import { loaded } from '../../parts/calls.svelte';
  import { notLoaded } from '../../parts/failures';
  import { whileShown } from '../../parts/late';
  import Loading from '../../parts/Loading.svelte';
  import Part from '../../parts/Part.svelte';
  import When from '../../parts/When.svelte';
  import type { Block } from './blocks';
  import Decision from './Decision.svelte';
  import { draftsOf } from './drafts.svelte';
  import PlanText from './PlanText.svelte';
  import Steps from './Steps.svelte';
  import { stageWords } from './words';

  interface Props {
    id: string;
    onopen: (id: string) => void;
    // the list leaves replaced plans out, so the title comes from here
    ontitle: (title: string) => void;
  }

  let { id, onopen, ontitle }: Props = $props();

  // its own copy: the text stays when a newer version takes its place
  const detail = loaded(() => live.call('plans.get', { planId: id }));

  const shown = whileShown();
  let text = $state<PlanText>();

  const listed = $derived(live.section('plans').get(id));
  const changed = $derived(
    [live.fresh, listed?.stage, listed?.changedAt, listed?.stepsDone].join(),
  );
  $effect(() => {
    void changed;
    // a replaced plan leaves the section and keeps its copy
    untrack(() => {
      if (listed || !detail.value) void detail.read();
    });
  });

  const plan = $derived(listed ?? detail.value?.plan);
  $effect(() => {
    if (plan) ontitle(plan.title);
  });

  const drafts = $derived(plan && draftsOf(id, plan.version));
  const unsaved = $derived(drafts?.halfWritten);
  $effect(() => drafts?.join(shown));
  $effect(() => {
    if (plan && plan.stage !== 'waitsForYou') untrack(() => drafts!.discard());
  });

  const newer = $derived(
    [...live.section('plans').values()]
      .filter(
        (other) =>
          plan &&
          other.number === plan.number &&
          other.chatId === plan.chatId &&
          other.version > plan.version &&
          other.stage !== 'replaced',
      )
      .sort((one, other) => other.version - one.version)[0],
  );

  async function comment({ number, quote }: Block, text: string): Promise<void> {
    const { version } = plan!;
    await live.call('plans.comment', { planId: id, version, block: number, quote, text });
    await detail.read();
  }

  const lost = ({ number }: Block) => ({
    key: `comment:${id}:${plan!.version}:${number}`,
    what: `Anmerkung zum Plan „${plan!.title}“ nicht gespeichert`,
  });

  const decide = (approved: boolean, reason: string | null) =>
    live.call('plans.decide', { planId: id, version: plan!.version, approved, reason });
</script>

{#if detail.value && plan}
  <p class="meta">
    Fassung {plan.version} · {stageWords[plan.stage]} · <When at={plan.changedAt} />
  </p>
  {#if newer || detail.problem}
    <div class="notices">
      {#if newer}
        <p class="newer" role="status">
          <span>
            Es gibt eine neue Fassung{unsaved === undefined
              ? ''
              : '. Deine Anmerkung steht noch an der alten Fassung.'}
          </span>
          <Button onclick={() => onopen(newer.id)}>Ansehen</Button>
        </p>
      {/if}
      {#if detail.problem}<Loading problem={notLoaded} onretry={detail.read} />{/if}
    </div>
  {/if}
  <PlanText
    bind:this={text}
    drafts={drafts!}
    {lost}
    title={plan.title}
    markdown={detail.value.markdown}
    comments={detail.value.comments}
    commentable={plan.stage === 'waitsForYou'}
    onsave={comment}
  />
  {#if detail.value.steps.length}
    <Part title="Schritte">
      {#snippet children(label)}
        <Steps steps={detail.value!.steps} {label} />
      {/snippet}
    </Part>
  {/if}
  {#key plan.version}
    <Decision
      waits={plan.stage === 'waitsForYou'}
      planId={id}
      version={plan.version}
      changedAt={plan.changedAt}
      title={plan.title}
      newer={newer?.version}
      onunsaved={unsaved === undefined ? undefined : () => void text!.show(unsaved)}
      ondecide={decide}
    />
  {/key}
{:else}
  <Loading problem={detail.problem && notLoaded} onretry={detail.read} />
{/if}

<style>
  .meta {
    margin-bottom: var(--space-12);
    color: var(--mid);
    font-size: var(--text-12);
  }

  .notices {
    position: sticky;
    z-index: 1;
    top: 0;
    margin-bottom: var(--space-12);
    border-block: 1px solid var(--edge);
    background: var(--void);
  }

  .newer {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-12);
    padding: var(--space-8) 0;
  }
</style>
