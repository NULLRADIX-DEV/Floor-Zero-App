<script lang="ts">
  import type { HTMLAttributes, KeyboardEventHandler, MouseEventHandler } from 'svelte/elements';
  import Button from './Button.svelte';
  import Say from './Say.svelte';

  interface Props extends Omit<HTMLAttributes<HTMLDivElement>, 'onkeydown'> {
    action: string;
    // without it the action submits the form around
    onaction?: MouseEventHandler<HTMLButtonElement>;
    oncancel: () => void;
    busy?: boolean;
    disabled?: boolean;
    onkeydown?: KeyboardEventHandler<HTMLButtonElement>;
    problem?: string;
  }

  let {
    action,
    onaction,
    oncancel,
    busy = false,
    disabled = false,
    onkeydown,
    problem,
    ...rest
  }: Props = $props();
</script>

<div>
  <div {...rest} class="row">
    <Button
      type={onaction ? 'button' : 'submit'}
      tone="strong"
      {busy}
      {disabled}
      {onkeydown}
      onclick={onaction}
    >
      {action}
    </Button>
    <Button tone="plain" disabled={busy} onclick={oncancel}>Abbrechen</Button>
  </div>
  {#if problem}<Say kind="trouble" text={problem} />{/if}
</div>

<style>
  .row {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-8);
  }
</style>
