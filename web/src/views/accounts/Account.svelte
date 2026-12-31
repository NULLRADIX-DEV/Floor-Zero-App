<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import type { AccountView, SaveAccountRequest } from '../../api/types.gen';
  import { appear } from '../../motion/appear';
  import Button from '../../parts/Button.svelte';
  import { action } from '../../parts/calls.svelte';
  import { escapeCloses } from '../../parts/escape';
  import { failed, failures } from '../../parts/failures';
  import { handOver } from '../../parts/focus';
  import FormButtons from '../../parts/FormButtons.svelte';
  import Copy from '../../parts/Copy.svelte';
  import Field from '../../parts/Field.svelte';
  import Meter from '../../parts/Meter.svelte';
  import { Refused } from '../../parts/late';
  import { readNumber } from '../../parts/readNumber';
  import Say from '../../parts/Say.svelte';
  import When from '../../parts/When.svelte';

  interface Props {
    // null is a new account
    account: AccountView | null;
    onclose?: () => void;
  }

  let { account, onclose }: Props = $props();

  const stages = {
    unmeasured: 'noch nichts gemessen',
    ready: 'bereit',
    full: 'voll',
    signInNeeded: 'Anmeldung fehlt',
    unusable: 'nicht nutzbar',
  };

  let draft = $state<{ name: string; folder: string; limit: string } | null>(null);
  let problems = $state<Partial<Record<string, string>>>({});
  let refused = $state<string>();
  const named = () => account?.name ?? draft!.name.trim();
  const saving = action(() => ({
    key: `account:save:${account?.id ?? named()}`,
    what: `Konto „${named()}“ nicht gespeichert`,
  }));
  const problem = $derived(refused ?? saving.problem);
  const opener = handOver();

  function edit(): void {
    problems = {};
    refused = undefined;
    saving.clear();
    draft = {
      name: account?.name ?? '',
      folder: '',
      limit: String(account?.maxParallel ?? ''),
    };
  }

  function close(): void {
    // the form stays while a call is out, or its answer would close the next one
    if (saving.busy) return;
    opener.expect();
    draft = null;
    onclose?.();
  }

  // the edit form of a new account is open from the start
  if (!untrack(() => account)) edit();

  async function send(request: SaveAccountRequest): Promise<void> {
    refused = undefined;
    saving.clear();
    await saving.run(async () => {
      const answer = await live.call('accounts.save', request);
      problems = Object.fromEntries(answer.problems.map(({ field, text }) => [field, text]));
      if (answer.problems.length > 0) {
        refused = answer.problems.find(({ field }) => !(field in fields))?.text;
        throw new Refused(answer.problems[0]!.text);
      }
      // the call is not yet seen as over
      opener.expect();
      draft = null;
      onclose?.();
    }, failed(failures.save));
  }

  function focusFirst(form: HTMLElement): void {
    form.querySelector('input')?.focus({ preventScroll: true });
    // after the focus, or the whole form would not fit
    form.scrollIntoView({ block: 'nearest' });
  }

  const fields = { name: true, folder: true, maxParallel: true };

  function save(event: SubmitEvent): void {
    event.preventDefault();
    const { name, folder, limit } = draft!;
    const maxParallel = limit.trim() === '' ? null : readNumber(limit);
    if (limit.trim() !== '' && !maxParallel) {
      problems = { maxParallel: 'Bitte eine ganze Zahl ab 1 oder leer lassen.' };
      return;
    }
    void send({
      id: account?.id ?? null,
      name: name.trim(),
      folder: folder.trim() || null,
      maxParallel,
    });
  }

  const workers = (running: number) =>
    running === 0
      ? 'Niemand arbeitet darauf'
      : `${running} ${running === 1 ? 'arbeitet' : 'arbeiten'} darauf`;
</script>

<article data-account={account?.id}>
  {#if account}
    <header>
      <h3>{account.name}</h3>
      <p class={['stage', { quiet: account.stage === 'ready' }]}>
        {stages[account.stage]}
        {#if account.stage === 'full' && account.freeAt}
          bis <When at={account.freeAt} />
        {/if}
      </p>
    </header>

    {#if account.stage === 'full'}
      <p>Die Arbeit pausiert, bis das Limit zurückgesetzt ist.</p>
    {/if}
    {#if account.stage === 'unusable'}
      {#if account.reason}<Say kind="trouble" text={account.reason} />{/if}
    {:else}
      {#if account.stage === 'signInNeeded'}
        <div class="signIn">
          <Copy text={account.signInCommand} />
          <p class="caption">In PowerShell einfügen. Anmelden tust du dich selbst.</p>
        </div>
      {/if}
      {#each account.windows as window (window.name)}
        <div>
          <Meter label={window.name} value={window.used} />
          {#if window.resetsAt}
            <p class="note">Neu ab <When at={window.resetsAt} /></p>
          {/if}
        </div>
      {/each}
    {/if}

    <p class="caption">
      {workers(account.running)}{account.maxParallel ? ` · höchstens ${account.maxParallel}` : ''}
    </p>
    {#if account.forecast}<p data-forecast>{account.forecast}</p>{/if}
  {:else}
    <h3>Neues Konto</h3>
  {/if}

  {#if draft}
    <form onsubmit={save} in:appear novalidate {@attach focusFirst} {@attach escapeCloses(close)}>
      <Field label="Name" bind:value={draft.name} problem={problems.name} autocomplete="off" />
      {#if !account}
        <Field
          label="Ordner"
          bind:value={draft.folder}
          hint="Leer lassen, dann schlägt Floor Zero einen vor."
          problem={problems.folder}
          autocomplete="off"
          spellcheck={false}
        />
      {/if}
      <Field
        label="Wie viele höchstens gleichzeitig darauf arbeiten"
        bind:value={draft.limit}
        placeholder="ohne Grenze"
        problem={problems.maxParallel}
        inputmode="numeric"
        autocomplete="off"
      />
      <FormButtons action="Speichern" oncancel={close} busy={saving.busy} {problem} />
    </form>
  {:else if account}
    {#if problem}<Say kind="trouble" text={problem} />{/if}
    <div>
      <Button tone="plain" aria-label="{account.name} ändern" onclick={edit} {@attach opener.take}>
        Ändern
      </Button>
    </div>
  {/if}
</article>

<style>
  article,
  form,
  .signIn {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }

  article {
    padding-bottom: var(--space-16);
    overflow-wrap: anywhere;
  }

  header {
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    align-items: baseline;
    gap: 0 var(--space-12);
  }

  .stage.quiet {
    color: var(--soft);
  }

  .note {
    margin-top: var(--space-4);
    color: var(--mid);
    font-size: var(--text-12);
  }

  article > div:last-child > :global([data-control='plain']) {
    margin-left: calc(var(--space-16) * -1);
  }
</style>
