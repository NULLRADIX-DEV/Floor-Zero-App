<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import type { MemoryBranchView, MemoryView } from '../../api/types.gen';
  import Ask from '../../parts/Ask.svelte';
  import Button from '../../parts/Button.svelte';
  import { action, isUnanswered } from '../../parts/calls.svelte';
  import Chips from '../../parts/Chips.svelte';
  import { escapeCloses } from '../../parts/escape';
  import { failed, failures } from '../../parts/failures';
  import { handOver } from '../../parts/focus';
  import FormButtons from '../../parts/FormButtons.svelte';
  import Field from '../../parts/Field.svelte';
  import Say from '../../parts/Say.svelte';
  import When from '../../parts/When.svelte';

  interface Props {
    // null is a new entry
    entry: MemoryView | null;
    branches: readonly MemoryBranchView[];
    onchanged: () => Promise<void>;
    onclose?: () => void;
    onediting?: (isOpen: boolean) => void;
    onremoved?: () => void;
  }

  let { entry, branches, onchanged, onclose, onediting, onremoved }: Props = $props();

  // changedAt is the one that was read, so the host can refuse a stale text
  let draft = $state<{
    branch: string;
    title: string;
    text: string;
    changedAt: string | null;
  } | null>(null);
  let missing = $state<string>();
  const saving = action(() => {
    const title = draft!.title.trim();
    return { key: `memory:save:${entry?.id ?? title}`, what: `Notiz „${title}“ nicht gespeichert` };
  });
  const removing = action(() => ({
    key: `memory:delete:${entry!.id}`,
    what: `Notiz „${entry!.title}“ nicht gelöscht`,
  }));
  const problem = $derived(missing ?? saving.problem ?? removing.problem);
  let asks = $state(false);
  const opener = handOver();

  function forget(): void {
    missing = undefined;
    saving.clear();
    removing.clear();
  }

  function edit(): void {
    forget();
    onediting?.(true);
    draft = {
      branch: entry?.branch ?? branches[0]?.branch ?? '',
      title: entry?.title ?? '',
      text: entry?.text ?? '',
      changedAt: entry?.changedAt ?? null,
    };
  }

  // the form of a new entry is open from the start
  if (!untrack(() => entry)) edit();

  const focusFirst = (form: HTMLElement) => form.querySelector('input')?.focus();

  function close(): void {
    if (saving.busy) return;
    shut();
  }

  function shut(): void {
    opener.expect();
    draft = null;
    onediting?.(false);
    onclose?.();
  }

  const unsaved = (error: unknown) => {
    const said = failed(failures.save)(error);
    const kept = 'Dein Text steht noch im Feld.';
    if (said === failures.save) return `${said} ${kept}`;
    return isUnanswered(error) ? `${kept} ${said}` : `Nicht gespeichert. ${kept} ${said}`;
  };

  async function save(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (saving.busy) return;
    forget();
    const { title, text } = draft!;
    if (!title.trim() || !text.trim()) {
      missing = 'Titel und Text fehlen noch.';
      return;
    }
    await saving.run(async () => {
      await live.call('memory.save', { id: entry?.id ?? null, ...draft! });
      await onchanged();
      shut();
    }, unsaved);
  }

  function remove(): void {
    forget();
    void removing.run(async () => {
      await live.call('memory.delete', { id: entry!.id });
      onremoved?.();
      await onchanged();
    }, failed(failures.erase));
  }
</script>

{#if draft}
  <form
    class={{ changes: entry }}
    onsubmit={save}
    novalidate
    {@attach focusFirst}
    {@attach escapeCloses(close)}
  >
    {#if !entry}
      <h3>Neuer Eintrag</h3>
      <Chips
        label="Wo es gilt"
        options={branches.map(({ branch, title }) => ({ value: branch, text: title }))}
        bind:chosen={draft.branch}
      />
    {/if}
    <Field label="Titel" bind:value={draft.title} autocomplete="off" />
    <Field label="Text" grows bind:value={draft.text} />
    <FormButtons action="Speichern" oncancel={close} busy={saving.busy} {problem} />
  </form>
{:else if entry}
  <article>
    <h4>{entry.title}</h4>
    <p class="text">{entry.text}</p>
    <p class="note">{entry.source} · <When at={entry.changedAt} /></p>
    <div class="actions">
      <Button
        tone="plain"
        aria-label="{entry.title} ändern"
        disabled={removing.busy}
        onclick={edit}
        {@attach opener.take}
      >
        Ändern
      </Button>
      <Button
        tone="plain"
        aria-label="{entry.title} löschen"
        busy={removing.busy}
        onclick={() => (asks = true)}
      >
        Löschen
      </Button>
    </div>
    {#if problem}<Say kind="trouble" text={problem} />{/if}
  </article>
  <Ask
    bind:open={asks}
    title="Eintrag löschen?"
    text="„{entry.title}“ weiß das Team danach nicht mehr."
    action="Löschen"
    onyes={remove}
  />
{/if}

<style>
  form {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
    padding: var(--space-12) 0;
  }

  .changes {
    border-top: 1px solid var(--line);
  }

  article {
    padding: var(--space-12) 0 var(--space-4);
    border-top: 1px solid var(--line);
    overflow-wrap: anywhere;
  }

  h4 {
    font-size: var(--text-14);
    font-weight: 500;
  }

  .text {
    margin-top: var(--space-4);
    color: var(--soft);
    white-space: pre-wrap;
  }

  .note {
    margin-top: var(--space-4);
    color: var(--mid);
    font-size: var(--text-12);
  }

  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-4);
    margin-left: calc(var(--space-16) * -1);
  }
</style>
