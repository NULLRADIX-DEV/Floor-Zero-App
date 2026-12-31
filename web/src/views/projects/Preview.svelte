<script lang="ts">
  import { live } from '../../api/live.svelte';
  import type { PreviewView } from '../../api/types.gen';
  import Button from '../../parts/Button.svelte';
  import { action } from '../../parts/calls.svelte';
  import { failed } from '../../parts/failures';
  import Say from '../../parts/Say.svelte';
  import { isShown } from '../../parts/preview';

  let { preview }: { preview: PreviewView } = $props();

  const opening = action();
  let blocked = $state<string>();

  // after a slow answer the browser may refuse the window, a new click may open it
  function show(url: string): void {
    // with 'noopener' a refusal could not be told from an opened window
    const opened = window.open(url, '_blank');
    if (opened) opened.opener = null;
    blocked = opened ? undefined : url;
  }

  const open = () =>
    opening.run(async () => {
      blocked = undefined;
      const { url } = await live.call('previews.open', { previewId: preview.id });
      show(url);
    }, failed('Nicht geöffnet. Versuch es noch einmal.'));
</script>

<div class="preview">
  <p>{preview.title}</p>
  {#if !preview.here}
    <p class="away">Liegt auf {preview.device}.</p>
  {:else if isShown(preview)}
    <Button busy={opening.busy} onclick={open}>Ansehen</Button>
  {/if}
</div>
{#if opening.problem}<Say kind="trouble" text={opening.problem} />{/if}
{#if blocked}
  <div class="blocked">
    <Say kind="trouble" text="Der Browser hat das neue Fenster blockiert." />
    <Button onclick={() => show(blocked!)}>Jetzt öffnen</Button>
  </div>
{/if}

<style>
  .preview {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-12);
    overflow-wrap: anywhere;
  }

  .blocked {
    display: grid;
    justify-items: start;
    gap: var(--space-8);
    padding: var(--space-8) 0;
  }

  .away {
    color: var(--mid);
    font-size: var(--text-12);
  }
</style>
