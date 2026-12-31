<script lang="ts">
  import { onDestroy } from 'svelte';
  import Button from '../../../parts/Button.svelte';
  import Chips from '../../../parts/Chips.svelte';
  import Field from '../../../parts/Field.svelte';
  import SecretField from '../../../parts/SecretField.svelte';
  import { problemAt } from '../problems';
  import { settings } from '../store.svelte';
  import SaveLine from './SaveLine.svelte';
  import Section from './Section.svelte';

  // in the first start the button that goes on stores, an update is stored without a change
  let { inSetup = false, updating = false }: { inSetup?: boolean; updating?: boolean } = $props();

  const connection = settings.connection;
  const fields = ['server', 'port', 'name', 'user'] as const;
  const labels = { server: 'Server', port: 'Port', name: 'Datenbankname', user: 'Benutzer' };
  const shown = [...fields, 'password', 'companyId'].map((name) => `database.${name}`);

  const unready = $derived(connection.answer?.reachable && !connection.answer.tablesReady);
  const companies = $derived(connection.answer?.companies ?? []);
  const problem = (name: string) => problemAt(connection.problems, `database.${name}`);

  onDestroy(() => connection.forgetPassword());
</script>

<Section title="Datenbank">
  <div class="fields">
    {#each fields as name (name)}
      <div class={name}>
        <Field
          label={labels[name]}
          autocomplete="off"
          spellcheck="false"
          inputmode={name === 'port' ? 'numeric' : undefined}
          bind:value={() => connection.form[name], (value) => connection.edit(name, value)}
          problem={problem(name)}
        />
      </div>
    {/each}
  </div>
  <SecretField
    label="Passwort"
    isSet={connection.hasPassword}
    bind:value={connection.password}
    problem={problem('password')}
  />
  {#if companies.length > 1}
    <Chips
      label="Welche Firma?"
      options={companies.map(({ id, name }) => ({ value: id, text: name }))}
      bind:chosen={() => connection.companyId ?? '', (id) => (connection.companyId = id)}
    />
  {/if}
  {#if inSetup && connection.changedSince}
    <p class="told" role="status">
      Du hast inzwischen etwas geändert. Drück noch einmal auf Weiter.
    </p>
  {/if}
  {#if unready}
    <p class="told">
      {inSetup
        ? 'Die Datenbank ist noch leer. Weiter richtet sie ein.'
        : 'Die Datenbank ist noch leer oder älter.'}
    </p>
  {:else if connection.answer?.message}
    <p class="told" role="status">{connection.answer.message}</p>
  {/if}
  <SaveLine
    failed={connection.failed ?? problem('companyId') ?? null}
    rest={connection.problems.filter(({ field }) => !shown.includes(field))}
  >
    <Button
      busy={connection.busy === 'check'}
      disabled={connection.busy === 'prepare'}
      onclick={() => connection.check()}
    >
      Prüfen
    </Button>
    {#if !inSetup}
      <Button
        busy={connection.busy === 'prepare'}
        disabled={connection.busy === 'check' || !(unready || updating || connection.changed)}
        onclick={() => connection.prepare()}
      >
        {unready ? 'Jetzt einrichten' : 'Speichern'}
      </Button>
    {/if}
  </SaveLine>
</Section>

<style>
  .fields {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 240px), 1fr));
    gap: var(--space-16);
  }

  .told {
    color: var(--soft);
    overflow-wrap: anywhere;
  }
</style>
