<script lang="ts">
  import { tick, untrack } from 'svelte';
  import Button from '../../parts/Button.svelte';
  import Field from '../../parts/Field.svelte';
  import { deciding } from '../../parts/deciding';
  import { escapeCloses } from '../../parts/escape';
  import { failed, failures } from '../../parts/failures';
  import { handOver } from '../../parts/focus';
  import FormButtons from '../../parts/FormButtons.svelte';
  import { guardLastClick } from '../../parts/guard';
  import Say from '../../parts/Say.svelte';
  import { keptSending } from '../../parts/calls.svelte';

  interface Props {
    // false once the plan is no longer to be decided
    waits: boolean;
    planId: string;
    version: number;
    changedAt: string;
    title: string;
    // shows a half written comment, which forbids deciding
    onunsaved?: () => void;
    // The number of a newer version, which forbids approving this one
    newer?: number;
    ondecide: (approved: boolean, reason: string | null) => Promise<unknown>;
  }

  let { waits, planId, version, changedAt, title, onunsaved, newer, ondecide }: Props = $props();

  const id = $props.id();
  let box = $state<HTMLElement>();
  let returning = $state(false);
  let reason = $state('');
  let missing = $state(false);
  type Sent = { words: string; at: string; reason: string | null };
  const decision = keptSending<Sent>(untrack(() => `plan:${planId}:${version}`));
  // while it waits, an answer only counts for the plan as it was then
  const said = $derived(
    decision.sent && (!waits || decision.sent.at === changedAt) ? decision.sent.words : undefined,
  );
  reason = untrack(() => decision.tried?.reason ?? '');
  const guard = deciding();
  const returnGuard = deciding();
  const answer = handOver();
  const opener = handOver();

  async function decide(approved: boolean, why: string | null): Promise<void> {
    answer.expect();
    const done = approved ? 'freigegeben' : 'zurückgegeben';
    const sent = await decision.send(
      { words: approved ? 'Freigegeben.' : 'Zurückgegeben.', at: changedAt, reason: why },
      { key: `plan:${planId}:${version}`, what: `Plan „${title}“ nicht ${done}` },
      () => ondecide(approved, why),
      failed(approved ? failures.approve : failures.giveBack),
    );
    // the form is not open again should the plan come back
    if (!sent) return;
    returning = false;
    reason = '';
  }

  function approve(event: MouseEvent): void {
    if (guard.allows(event)) void decide(true, null);
  }

  async function giveBack(event: MouseEvent): Promise<void> {
    if (returning) {
      missing = !reason.trim();
      if (!missing && returnGuard.allows(event)) await decide(false, reason.trim());
      return;
    }
    guardLastClick();
    returning = true;
    await tick();
    box!.querySelector('textarea')!.focus();
  }

  function cancel(): void {
    guardLastClick();
    opener.expect();
    returning = false;
    missing = false;
  }
</script>

{#if said || waits}
  <div class="decision" bind:this={box}>
    {#if said}
      <p role="status" tabindex="-1" {@attach answer.take}>{said}</p>
    {:else}
      {#if returning}
        <div class="reason" {@attach escapeCloses(cancel)}>
          <Field
            label="Grund"
            grows
            bind:value={reason}
            problem={missing && !reason.trim()
              ? 'Schreib kurz, warum du ihn zurückgibst.'
              : undefined}
          />
          <FormButtons
            action="Zurückgeben"
            onaction={giveBack}
            oncancel={cancel}
            busy={decision.busy}
            disabled={onunsaved !== undefined}
            onkeydown={returnGuard.noEnter}
            problem={decision.problem}
            {@attach returnGuard.watch}
          />
        </div>
      {:else}
        <p class="buttons" {@attach guard.watch}>
          <Button
            tone="strong"
            busy={decision.busy}
            disabled={newer !== undefined || onunsaved !== undefined}
            aria-describedby={newer !== undefined || onunsaved ? id : undefined}
            onclick={approve}
            onkeydown={guard.noEnter}
          >
            Freigeben
          </Button>
          <Button
            busy={decision.busy}
            onclick={giveBack}
            onkeydown={guard.noEnter}
            {@attach opener.take}
          >
            Zurückgeben
          </Button>
        </p>
      {/if}
      {#if newer !== undefined}
        <p {id} class="why">
          Inzwischen gibt es Fassung {newer}. Sieh sie dir an, bevor du freigibst.
        </p>
      {:else if onunsaved}
        <div class="why">
          <p {id}>Du hast eine Anmerkung angefangen. Merke sie oder brich sie ab.</p>
          <Button tone="plain" onclick={onunsaved}>Zur Anmerkung</Button>
        </div>
      {/if}
      {#if decision.problem && !returning}<Say kind="trouble" text={decision.problem} />{/if}
    {/if}
  </div>
{/if}

<style>
  .decision {
    display: grid;
    gap: var(--space-12);
    margin-top: var(--space-24);
  }

  .reason {
    display: grid;
    gap: var(--space-12);
  }

  .buttons {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
  }

  .why {
    display: grid;
    justify-items: start;
    color: var(--soft);
    font-size: var(--text-13);
  }

  .why > :global(button) {
    margin-left: calc(var(--space-16) * -1);
  }
</style>
