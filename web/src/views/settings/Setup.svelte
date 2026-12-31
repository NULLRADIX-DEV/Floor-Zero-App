<script lang="ts">
  import { tick } from 'svelte';
  import { layout } from '../../frame/layout.svelte';
  import { appear } from '../../motion/appear';
  import Button from '../../parts/Button.svelte';
  import { notLoaded } from '../../parts/failures';
  import Loading from '../../parts/Loading.svelte';
  import SignButton from '../../parts/SignButton.svelte';
  import Apply from './Apply.svelte';
  import Database from './groups/Database.svelte';
  import Device from './groups/Device.svelte';
  import Person from './groups/Person.svelte';
  import Projects from './groups/Projects.svelte';
  import Accounts from './steps/Accounts.svelte';
  import { settings } from './store.svelte';

  const titles = ['Datenbank', 'Du und dieses Gerät', 'Projekte', 'Konto'];
  const done = titles.length;
  const goOn = [
    () => settings.connection.prepare(),
    async () => {
      const person = await settings.person.save();
      const device = await settings.device.save();
      return person && device;
    },
    () => settings.projects.save(),
    () => settings.accounts.finish(),
  ];

  let dialog: HTMLDialogElement;
  let heading = $state<HTMLElement>();
  let busy = $state(false);

  const update = $derived(!settings.setup.running);
  const step = $derived(update ? 0 : settings.setup.step);

  $effect(() => dialog.showModal());

  async function turn(to: number): Promise<void> {
    settings.setup.step = to;
    await tick();
    dialog.scrollTop = 0;
    heading?.focus();
  }

  async function next(): Promise<void> {
    busy = true;
    if (await goOn[step]!()) await turn(step + 1);
    else {
      await tick();
      dialog.querySelector('[role="alert"]')?.scrollIntoView({ block: 'center' });
    }
    busy = false;
  }

  async function start(): Promise<void> {
    settings.setup.running = false;
    settings.setup.step = 0;
    // a sheet that is leaving keeps its dialog, and that would hold the focus
    await tick();
    layout.closeSheet();
    // the sheet gives the focus back first, then the chat takes it
    await tick();
    layout.write();
  }

  // only the update can be left, the first start has nothing behind it
  function leave(event: Event): void {
    event.preventDefault();
    if (update) layout.closeSheet();
  }
</script>

<dialog
  aria-label="Einrichtung"
  bind:this={dialog}
  oncancel={leave}
  onclose={({ currentTarget }) => currentTarget.isConnected && !update && currentTarget.showModal()}
>
  <div class="page">
    {#if step === done}
      <div class="end" in:appear>
        <h2 tabindex="-1" bind:this={heading}>Fertig. Schreib Helena, was ansteht.</h2>
        <Button tone="strong" onclick={start}>Zu Helena</Button>
      </div>
    {:else}
      <header>
        <div>
          {#if !update}<p class="caption">Schritt {step + 1} von {done}</p>{/if}
          <h2 tabindex="-1" bind:this={heading}>{titles[step]}</h2>
        </div>
        {#if update}<SignButton
            sign="close"
            label="Schließen"
            onclick={() => layout.closeSheet()}
          />{/if}
      </header>
      {#if settings.failed || !settings.view}
        <Loading
          problem={settings.failed ? notLoaded : undefined}
          onretry={() => settings.load()}
        />
      {/if}
      {#if !update && step === 0}
        <p class="intro">
          Floor Zero richtet sich in vier kurzen Schritten ein, das dauert wenige Minuten.
        </p>
      {/if}
      {#key step}
        <div class="step" in:appear>
          {#if !settings.view}
            <!-- nothing to fill in yet -->
          {:else if step === 0}
            <Database inSetup={!update} updating={update} />
          {:else if step === 1}
            <Person inSetup />
            <Device inSetup />
          {:else if step === 2}
            <Projects inSetup />
          {:else}
            <Accounts />
          {/if}
        </div>
      {/key}
      {#if update}
        <Apply />
      {:else if settings.view}
        <footer>
          {#if step}<Button disabled={busy} onclick={() => turn(step - 1)}>Zurück</Button>{/if}
          <Button
            tone="strong"
            {busy}
            disabled={settings.connection.busy === 'check'}
            onclick={next}
          >
            Weiter
          </Button>
        </footer>
      {/if}
    {/if}
  </div>
</dialog>

<style>
  dialog {
    width: 100%;
    max-width: none;
    height: 100%;
    max-height: none;
    padding: 0;
    border: 0;
    border-radius: 0;
    overflow: auto;
  }

  .page {
    display: flex;
    flex-direction: column;
    gap: var(--space-24);
    width: min(var(--sheet-wide), 100%);
    min-height: 100%;
    margin: auto;
    padding: var(--head) var(--margin) 0;
  }

  header {
    display: flex;
    justify-content: space-between;
    align-items: start;
    gap: var(--space-12);
  }

  header > div {
    display: grid;
    gap: var(--space-8);
  }

  h2 {
    font-size: var(--text-30);
  }

  .intro {
    color: var(--soft);
  }

  .step {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-16);
  }

  .step > :global(section) {
    border-top: 0;
    padding: 0;
  }

  .step > :global(section:only-child > h3) {
    display: none;
  }

  .step > :global(section + section) {
    padding-top: var(--space-24);
    border-top: 1px solid var(--line);
  }

  footer {
    display: flex;
    position: sticky;
    bottom: 0;
    justify-content: end;
    gap: var(--space-8);
    margin-top: auto;
    padding: var(--space-16) 0 var(--space-24);
    background: var(--void);
  }

  .end {
    display: grid;
    justify-items: center;
    gap: var(--space-24);
    margin: auto;
    text-align: center;
  }
</style>
