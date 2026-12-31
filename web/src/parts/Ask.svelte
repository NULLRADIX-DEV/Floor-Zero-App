<script lang="ts">
  import Button from './Button.svelte';
  import { guardLastClick, stillness, type Stillness } from './guard';

  interface Props {
    open: boolean;
    title: string;
    text: string;
    action: string;
    cancel?: string;
    onyes: () => void;
  }

  let { open = $bindable(), title, text, action, cancel = 'Abbrechen', onyes }: Props = $props();

  const id = $props.id();
  let dialog: HTMLDialogElement;
  let buttons: HTMLElement;
  let still: Stillness | undefined;

  $effect(() => {
    if (!open) return;
    const shown = dialog;
    shown.showModal();
    still = stillness(buttons.lastElementChild!);
    return () => {
      still?.stop();
      shown.close();
      guardLastClick();
    };
  });

  const close = () => {
    open = false;
  };

  function agree(event: Event): void {
    if (!still?.allows(event)) return;
    close();
    onyes();
  }
</script>

<dialog
  role="alertdialog"
  aria-labelledby="{id}-title"
  aria-describedby="{id}-text"
  bind:this={dialog}
  oncancel={(event) => {
    event.preventDefault();
    close();
  }}
  onclose={({ currentTarget }) => {
    if (!currentTarget.open) close();
  }}
>
  <h2 id="{id}-title">{title}</h2>
  <p id="{id}-text">{text}</p>
  <div bind:this={buttons}>
    <Button onclick={close}>{cancel}</Button>
    <Button tone="strong" onclick={agree}>{action}</Button>
  </div>
</dialog>

<style>
  dialog {
    width: min(var(--sheet) + var(--space-24) * 2, 100% - var(--margin));
    overflow-wrap: anywhere;
  }

  p {
    margin-top: var(--space-8);
    color: var(--soft);
  }

  div {
    display: flex;
    flex-wrap: wrap;
    justify-content: end;
    gap: var(--space-8);
    margin-top: var(--space-20);
  }

  /* stacked for a finger, so both get the whole row */
  @media (max-width: 479px) {
    div > :global(button) {
      flex: 1 1 auto;
    }
  }
</style>
