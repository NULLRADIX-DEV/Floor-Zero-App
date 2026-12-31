<script lang="ts">
  import { place } from '../../journeys/places.svelte';
  import Button from '../../parts/Button.svelte';
  import Check from '../../parts/Check.svelte';
  import { deciding } from '../../parts/deciding';
  import Menu from '../../parts/Menu.svelte';
  import Row from '../../parts/Row.svelte';
  import Say from '../../parts/Say.svelte';
  import When from '../../parts/When.svelte';
  import { usd } from '../../parts/usd';
  import '../clamp.css';
  import { stateWords, type Todo } from './todos';

  interface Props {
    todo: Todo;
    name: string | undefined;
    problem: string | undefined;
    isCancelling: boolean;
    onopen: () => void;
    ontick: () => void;
    onurgent: () => void;
    oncancel: () => void;
  }

  let { todo, name, problem, isCancelling, onopen, ontick, onurgent, oncancel }: Props = $props();

  let unfolded = $state(false);
  // no host call takes a tick back, so it only counts on a row that was seen at rest
  const guard = deciding();

  function press(event: MouseEvent): void {
    if (event.target instanceof HTMLInputElement && !guard.allows(event)) event.preventDefault();
  }

  const order = $derived(todo.order);
  const isTicked = $derived(order?.state === 'checkedOff');
  const tickable = $derived(order?.state === 'done' || isTicked);
  const stoppable = $derived(order !== null && !tickable);
  // the heading of the group already says these
  const usual: readonly string[] = [stateWords.running, stateWords.done, stateWords.checkedOff];
  const facts = $derived(
    [
      name,
      isCancelling && stoppable
        ? 'Wird abgebrochen'
        : usual.includes(todo.state)
          ? undefined
          : todo.state,
      order?.urgent && !tickable ? 'Dringend' : undefined,
    ].filter(Boolean),
  );
</script>

{#snippet parts()}
  <ul>
    {#each todo.parts as part (part.id)}
      <li>
        <span>{part.title}</span>
        <span class="faint">
          {stateWords[part.state]}{part.reason ? `: ${part.reason}` : ''}
        </span>
      </li>
    {/each}
  </ul>
{/snippet}

<Row
  columns="{tickable ? 'var(--box) ' : ''}minmax(0, 1fr) var(--control)"
  label="Gespräch zu {todo.title} öffnen"
  onclick={onopen}
  bind:open={unfolded}
  folded={todo.parts.length ? parts : undefined}
>
  {#if tickable}
    <!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_static_element_interactions -->
    <span onclickcapture={press} {@attach guard.watch}>
      <Check
        label="{todo.title} abhaken"
        hideLabel
        disabled={isTicked}
        bind:checked={() => isTicked, ontick}
      />
    </span>
  {/if}
  <div class={['text', { quiet: isTicked }]} {@attach place(`todo:${todo.id}`)}>
    <span class="three-lines" title={todo.title}>{todo.title}</span>
    <span class="caption">{facts.join(' · ')} · <When at={todo.since} /></span>
    {#if todo.reason && !tickable}<span class="caption">{todo.reason}</span>{/if}
    {#if order}
      <span class="faint" title="Rechenwert, keine Rechnung">Verbrauch {usd(order.costUsd)}</span>
    {/if}
    {#if todo.parts.length}
      <span class="unfold">
        <Button tone="plain" aria-expanded={unfolded} onclick={() => (unfolded = !unfolded)}>
          {todo.parts.length === 1 ? '1 Teil' : `${todo.parts.length} Teile`}
        </Button>
      </span>
    {/if}
    {#if problem}<Say kind="trouble" text={problem} />{/if}
  </div>
  {#if stoppable}
    <Menu
      label="Mehr zu {todo.title}"
      entries={[
        { text: 'Dringend', disabled: order!.urgent || isCancelling, onclick: onurgent },
        { text: 'Abbrechen', disabled: isCancelling, onclick: oncancel },
      ]}
    />
  {/if}
</Row>

<style>
  .text {
    display: grid;
    gap: var(--space-4);
    justify-items: start;
  }

  .quiet {
    color: var(--mid);
  }

  .quiet .caption {
    color: inherit;
  }

  .faint {
    color: var(--mid);
    font-size: var(--text-12);
  }

  .unfold {
    margin-left: calc(var(--space-16) * -1);
  }

  ul {
    display: grid;
    gap: var(--space-8);
    padding: 0 0 0 calc(var(--box) + var(--space-12));
    list-style: none;
    font-size: var(--text-13);
  }

  li {
    display: grid;
  }
</style>
