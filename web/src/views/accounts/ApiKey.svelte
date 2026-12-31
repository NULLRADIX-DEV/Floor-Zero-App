<script lang="ts">
  import { live } from '../../api/live.svelte';
  import Ask from '../../parts/Ask.svelte';
  import Button from '../../parts/Button.svelte';
  import { action, isUnanswered } from '../../parts/calls.svelte';
  import { failed, failures } from '../../parts/failures';
  import GroupTitle from '../../parts/GroupTitle.svelte';
  import SecretField from '../../parts/SecretField.svelte';

  let { isSet, onchange }: { isSet: boolean; onchange: (isSet: boolean) => void } = $props();

  let value = $state<string | null>(null);
  let asks = $state(false);
  const saving = action(() => ({
    key: 'apiKey:save',
    what: 'API-Schlüssel nicht gespeichert',
    // never the message of the host here either
    reason: (error) =>
      isUnanswered(error)
        ? 'Keine Antwort, ob er angekommen ist, ist nicht bekannt.'
        : 'Gib ihn noch einmal ein.',
  }));
  const removing = action(() => ({ key: 'apiKey:remove', what: 'API-Schlüssel nicht entfernt' }));

  // never the message of the host: it could repeat the key
  const unsaved = (error: unknown) =>
    isUnanswered(error)
      ? 'Keine Antwort. Ob der Schlüssel gespeichert ist, ist nicht bekannt.'
      : 'Nicht gespeichert. Gib den Schlüssel noch einmal ein.';

  // what was typed during the call stays
  function emptied(): void {
    if (value === '') value = null;
  }

  function save(): void {
    const typed = value?.trim();
    if (!typed || saving.busy) return;
    value = '';
    removing.clear();
    void saving.run(async () => {
      await live.call('apiKey.set', { value: typed });
      emptied();
      onchange(true);
    }, unsaved);
  }

  function remove(): void {
    saving.clear();
    void removing.run(async () => {
      await live.call('apiKey.remove', {});
      emptied();
      onchange(false);
    }, failed(failures.remove));
  }

  function enter(event: KeyboardEvent): void {
    if (event.key !== 'Enter' || !(event.target instanceof HTMLInputElement)) return;
    event.preventDefault();
    save();
  }
</script>

<section aria-labelledby="api-key">
  <GroupTitle id="api-key" title="API-Schlüssel" />
  <p class="caption">
    {isSet ? 'Hinterlegt' : 'Nicht hinterlegt'}. Nur zum Fertigmachen und Sichern, höchstens 5
    Dollar je Lauf.
  </p>
  <!-- no form: a browser would offer to keep the key -->
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div onkeydown={enter}>
    <SecretField
      label="Schlüssel"
      {isSet}
      bind:value
      problem={saving.problem ?? removing.problem}
    />
  </div>
  {#if value?.trim()}
    <div><Button tone="strong" busy={saving.busy} onclick={save}>Schlüssel speichern</Button></div>
  {:else if isSet && value === null}
    <div>
      <Button busy={removing.busy} onclick={() => (asks = true)}>Schlüssel entfernen</Button>
    </div>
  {/if}
</section>

<Ask
  bind:open={asks}
  title="Schlüssel entfernen?"
  text="Ohne ihn kann Floor Zero nicht mehr über die API fertigmachen und sichern."
  action="Entfernen"
  onyes={remove}
/>

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }
</style>
