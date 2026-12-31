<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../../api/live.svelte';
  import type { ChatEntry } from '../../../api/types.gen';
  import Button from '../../../parts/Button.svelte';
  import Card from '../../../parts/Card.svelte';
  import Chips from '../../../parts/Chips.svelte';
  import Field from '../../../parts/Field.svelte';
  import { failed, failures } from '../../../parts/failures';
  import { handOver } from '../../../parts/focus';
  import Say from '../../../parts/Say.svelte';
  import { keptSending } from '../../../parts/calls.svelte';

  let { entry }: { entry: ChatEntry } = $props();

  const id = $props.id();
  const question = $derived(entry.question!);
  const asker = $derived(live.section('people').get(question.personId ?? '')?.name);
  type Reply = { picked: string; words: string; text: string };
  const reply = keptSending<Reply>(untrack(() => `question:${question.id}`));

  let picked = $state(untrack(() => reply.tried?.picked ?? ''));
  let words = $state(untrack(() => reply.tried?.words ?? ''));
  const sentence = handOver();

  const options = $derived(
    [...new Set(question.options)].map((option) => ({ value: option, text: option })),
  );
  const answer = $derived([picked, words.trim()].filter(Boolean).join('\n'));
  const given = $derived(
    question.state === 'answered' ? question.answer : (reply.sent?.text ?? null),
  );
  const isOpen = $derived(question.state === 'open' && reply.sent === undefined);

  const submit = () => {
    const text = answer;
    sentence.expect();
    void reply.send(
      { picked, words, text },
      { key: `question:${question.id}`, what: `Antwort auf „${question.text}“ nicht gesendet` },
      () => live.call('questions.answer', { questionId: question.id, answer: text }),
      failed(failures.answer),
    );
  };
</script>

<Card tone="asks" at={`card:${question.id}`}>
  <section aria-labelledby="{id}-question">
    <h3 id="{id}-question">{question.text}</h3>
    {#if isOpen && question.blocking && asker}
      <p class="caption">{asker} wartet auf dich</p>
    {/if}

    {#if isOpen}
      {#if options.length}
        <Chips label="Auswahl" hideLabel {options} bind:chosen={picked} />
      {/if}
      <Field label="Eigene Antwort" bind:value={words} grows />
      <div>
        <Button tone="strong" busy={reply.busy} disabled={!answer} onclick={submit}>
          Antworten
        </Button>
      </div>
      {#if reply.problem}<Say kind="trouble" text={reply.problem} />{/if}
    {:else if given !== null}
      <div tabindex="-1" {@attach sentence.take}>
        <p class="caption">Deine Antwort</p>
        <p class="answer" data-testid="answer">{given}</p>
      </div>
    {:else}
      <p class="caption" role="status">Hat sich erledigt.</p>
    {/if}
  </section>
</Card>

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }

  h3 {
    white-space: pre-wrap;
  }

  h3 + .caption {
    margin-top: calc(var(--space-8) * -1);
  }

  .answer {
    white-space: pre-wrap;
  }
</style>
