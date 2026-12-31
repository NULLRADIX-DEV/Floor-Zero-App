<script lang="ts">
  import { place } from '../journeys/places.svelte';
  import { ridesAlong } from '../motion/aside.svelte';
  import Button from '../parts/Button.svelte';
  import Field from '../parts/Field.svelte';
  import { Line } from '../parts/line.svelte';
  import { layout } from './layout.svelte';

  const line = new Line();

  async function send(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    // an open chat shows the topic by itself and keeps its front
    if ((await line.send(() => layout.chat !== null)) && !layout.chat) layout.write();
  }

  function refuseFiles(event: DragEvent): void {
    if (event.defaultPrevented || !event.dataTransfer?.types.includes('Files')) return;
    event.preventDefault();
    event.dataTransfer.dropEffect = 'none';
  }
</script>

<!-- a file dropped beside the chat would replace the page and every draft -->
<svelte:window ondragover={refuseFiles} ondrop={refuseFiles} />

<form
  data-write
  hidden={layout.chat !== null}
  onsubmit={send}
  {@attach ridesAlong(() => layout.dockSpace, 0.5)}
  {@attach place('chat-line')}
>
  <Field
    label="Nachricht an Helena"
    hideLabel
    placeholder={line.waiting ? `wird gesendet · ${line.waiting}` : 'Sag Helena, was ansteht'}
    autocomplete="off"
    bind:value={line.text}
    problem={line.problem}
  >
    {#snippet end()}
      <Button tone="strong" type="submit" busy={line.sending}>Senden</Button>
    {/snippet}
  </Field>
</form>

<style>
  form {
    border-radius: var(--radius-40);
  }

  form > :global(* > .pill) {
    background: var(--glass);
    border-color: var(--edge);
  }
</style>
