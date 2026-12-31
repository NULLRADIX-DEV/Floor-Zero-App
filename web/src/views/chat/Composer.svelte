<script lang="ts">
  import { place } from '../../journeys/places.svelte';
  import Button from '../../parts/Button.svelte';
  import Check from '../../parts/Check.svelte';
  import Field from '../../parts/Field.svelte';
  import { outbox } from '../../parts/outbox.svelte';
  import { chats, newChat } from './chats.svelte';
  import ProjectPick from './ProjectPick.svelte';
  import Uploads from './Uploads.svelte';

  interface Props {
    key: string;
    name: string;
    working: boolean;
    dropping: boolean;
    onsent: (from: string, to: string) => void;
  }

  let { key, name, working, dropping, onsent }: Props = $props();

  let chooser: HTMLInputElement;

  const draft = $derived(chats.draft(key));
  const isNew = $derived(key === newChat);
  // the new topic is on its way, from here or from the line below
  const making = $derived(isNew && (draft.sending || outbox.opening?.chatId === null));

  async function send(event?: Event): Promise<void> {
    event?.preventDefault();
    const from = key;
    const to = await chats.send(from);
    if (to !== undefined) onsent(from, to);
  }

  function press(event: KeyboardEvent): void {
    // 229: an input method composes, its Enter only takes the word
    const composing = event.isComposing || event.keyCode === 229;
    if (event.key !== 'Enter' || event.shiftKey || composing) return;
    void send(event);
  }

  function choose(): void {
    chats.attach(key, chooser.files!);
    chooser.value = '';
  }
</script>

<form data-write onsubmit={send} {@attach place('chat-line')}>
  {#if dropping}<p class="hint">Loslassen, um die Datei anzuhängen.</p>{/if}
  {#if working}
    <p class="hint">
      {name} arbeitet gerade und liest deine Nachricht, ohne von vorn anzufangen.
    </p>
  {/if}
  <Uploads files={draft.files} onremove={(file) => chats.detach(key, file)} />
  <Field
    label="Nachricht an {name}"
    hideLabel
    grows
    placeholder={isNew ? `Sag ${name}, was ansteht` : `Nachricht an ${name}`}
    autocomplete="off"
    bind:value={draft.text}
    problem={draft.problem}
    onkeydown={press}
  >
    {#snippet end()}
      <Button tone="strong" type="submit" busy={draft.uploading || making}>Senden</Button>
    {/snippet}
  </Field>
  <div class="options">
    <Button tone="plain" onclick={() => chooser.click()}>Datei anhängen</Button>
    <input type="file" multiple hidden bind:this={chooser} onchange={choose} />
    {#if isNew}
      <ProjectPick bind:chosen={draft.projects} />
      <Check label="Erst planen" bind:checked={draft.planFirst} />
    {/if}
  </div>
</form>

<style>
  form {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-8);
    padding: var(--space-16) var(--space-20);
    border-top: 1px solid var(--line);
  }

  .hint {
    color: var(--soft);
    font-size: var(--text-12);
  }

  .options {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    column-gap: var(--space-4);
  }

  /* its text stands under the field, rings stay apart */
  .options > :global([data-control='plain']:first-child) {
    margin-left: calc(var(--space-16) * -1);
  }

  .options > :global([data-control='plain']:focus-visible) {
    outline-offset: -1px;
  }
</style>
