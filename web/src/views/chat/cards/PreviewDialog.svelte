<script lang="ts">
  import { onMount } from 'svelte';
  import type { PreviewView } from '../../../api/types.gen';
  import { guardLastClick } from '../../../parts/guard';
  import Loading from '../../../parts/Loading.svelte';
  import SignButton from '../../../parts/SignButton.svelte';
  import { previewLink } from './previewLink.svelte';
  import PreviewMedia from './PreviewMedia.svelte';

  let { preview, onclose }: { preview: PreviewView; onclose: () => void } = $props();

  const id = $props.id();
  const link = previewLink(() => preview.id);

  let dialog: HTMLDialogElement;

  // not in an effect: open() reads what it writes and would start itself again
  onMount(() => {
    dialog.showModal();
    void link.open();
    return guardLastClick;
  });
</script>

<dialog aria-labelledby={id} bind:this={dialog} {onclose}>
  <header>
    <h2 {id}>{preview.title}</h2>
    <SignButton
      sign="close"
      label="Schließen"
      onclick={({ currentTarget }) => currentTarget.closest('dialog')!.close()}
    />
  </header>
  {#if link.problem}
    <Loading problem={link.problem} onretry={link.open} />
  {:else if link.url}
    <PreviewMedia {preview} url={link.url} large onerror={link.broke} />
  {:else}
    <Loading />
  {/if}
</dialog>

<style>
  dialog {
    width: min(1100px, calc(100% - var(--margin)));
    max-height: calc(100% - var(--margin));
  }

  header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-12);
    margin-bottom: var(--space-12);
  }

  h2 {
    min-width: 0;
    overflow-wrap: anywhere;
  }
</style>
