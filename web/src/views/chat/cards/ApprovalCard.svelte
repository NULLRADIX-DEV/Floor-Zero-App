<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../../api/live.svelte';
  import type { ChatEntry, LastingKindView } from '../../../api/types.gen';
  import Button from '../../../parts/Button.svelte';
  import Card from '../../../parts/Card.svelte';
  import { deciding } from '../../../parts/deciding';
  import { failed, failures } from '../../../parts/failures';
  import { handOver } from '../../../parts/focus';
  import { keptSending } from '../../../parts/calls.svelte';
  import { isShortened, readable } from '../../../parts/readable';
  import Say from '../../../parts/Say.svelte';
  import Decided from './Decided.svelte';

  let { entry }: { entry: ChatEntry } = $props();

  const id = $props.id();
  const approval = $derived(entry.approval!);
  const decision = keptSending<'granted' | 'refused'>(untrack(() => `approval:${approval.id}`));
  const guard = deciding();
  const answer = handOver();

  const outcome = $derived(approval.state === 'open' ? (decision.sent ?? 'open') : approval.state);
  const isLasting = $derived(approval.lasting.length > 0);

  const asks = $derived(
    JSON.stringify([approval.reason, approval.folder, approval.call, approval.lasting]),
  );
  // whatever changes in it has to be seen again before a click counts
  function watch(node: Element): () => void {
    void asks;
    return guard.watch(node);
  }

  const reach = (kind: LastingKindView) =>
    kind.oneFile ? 'diese Datei, solange ihr Inhalt gleich bleibt' : 'jeder Befehl dieser Art';

  const decide = (granted: boolean) => (event: MouseEvent) => {
    if (!guard.allows(event)) return;
    answer.expect();
    const asked = `„${readable(approval.reason)}“`;
    void decision.send(
      granted ? 'granted' : 'refused',
      {
        key: `approval:${approval.id}`,
        what: granted
          ? `Zustimmung zu ${asked} nicht erteilt`
          : `Ablehnung von ${asked} nicht gesendet`,
      },
      () => live.call('approvals.decide', { approvalId: approval.id, granted }),
      failed(granted ? failures.grant : failures.refuse),
    );
  };
</script>

<Card tone="asks" at={`card:${approval.id}`}>
  <section aria-labelledby="{id}-reason">
    <h3 id="{id}-reason">{readable(approval.reason)}</h3>
    <div>
      <p class="caption">Ordner</p>
      <p><code>{readable(approval.folder)}</code></p>
    </div>
    <div>
      <p class="caption">Aufruf</p>
      <pre><code>{readable(approval.call)}</code></pre>
      {#if isShortened(approval.call)}<p class="cut">Der Aufruf ist gekürzt.</p>{/if}
    </div>

    {#if outcome === 'open'}
      {#if isLasting}
        <div>
          <p class="caption">
            {approval.lasting.length > 1
              ? 'Diese Befehle fragen dann nicht mehr.'
              : 'Diese Art von Befehl fragt dann nicht mehr.'}
          </p>
          <ul>
            {#each approval.lasting as kind}
              <li>
                <code>{readable(kind.name)}</code>
                <span class="caption">{reach(kind)}</span>
                {#if kind.changed}<span class="changed">
                    geändert seit der letzten Erlaubnis
                  </span>{/if}
              </li>
            {/each}
          </ul>
        </div>
      {/if}
      <div class="buttons" {@attach watch}>
        <Button tone="strong" busy={decision.busy} onclick={decide(true)} onkeydown={guard.noEnter}>
          {isLasting ? 'Immer erlauben' : 'Einmal erlauben'}
        </Button>
        <Button busy={decision.busy} onclick={decide(false)} onkeydown={guard.noEnter}>
          Ablehnen
        </Button>
      </div>
      {#if decision.problem}<Say kind="trouble" text={decision.problem} />{/if}
    {:else}
      <div tabindex="-1" {@attach answer.take}>
        <Decided state={outcome} at={approval.state === 'open' ? null : approval.decidedAt} />
      </div>
    {/if}
  </section>
</Card>

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-16);
  }

  code {
    overflow-wrap: anywhere;
  }

  /* never cut: it wraps and grows as far as the call goes, in the order it is written */
  pre {
    overflow: visible;
    margin-top: var(--space-4);
    direction: ltr;
    unicode-bidi: bidi-override;
    white-space: pre-wrap;
  }

  .cut {
    margin-top: var(--space-4);
  }

  ul {
    display: grid;
    gap: var(--space-8);
    margin-top: var(--space-8);
    padding: 0;
    list-style: none;
  }

  li {
    display: grid;
  }

  .changed {
    font-size: var(--text-13);
  }

  .buttons {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: var(--space-8);
    max-width: var(--sheet);
  }
</style>
