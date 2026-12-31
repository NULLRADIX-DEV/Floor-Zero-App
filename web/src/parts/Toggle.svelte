<script module lang="ts">
  import type { HTMLInputAttributes } from 'svelte/elements';

  export interface ToggleProps extends Pick<HTMLInputAttributes, 'disabled' | 'onchange'> {
    label: string;
    hideLabel?: boolean;
    checked: boolean;
    hint?: string;
    problem?: string;
  }
</script>

<script lang="ts">
  import Note from './Note.svelte';
  import Sign from './Sign.svelte';

  let {
    kind,
    label,
    hideLabel = false,
    checked = $bindable(),
    hint,
    problem,
    ...rest
  }: ToggleProps & { kind: 'check' | 'switch' } = $props();

  const id = $props.id();
</script>

<div class={kind}>
  <label>
    <input
      {...rest}
      type="checkbox"
      role={kind === 'switch' ? 'switch' : undefined}
      aria-invalid={problem ? 'true' : undefined}
      aria-describedby={problem || hint ? `${id}-note` : undefined}
      bind:checked
    />
    {#if kind === 'check'}<Sign name="check" />{/if}
    <span class={['label', { unseen: hideLabel }]}>{label}</span>
  </label>
  {#if hint || problem}
    <div class="note"><Note id="{id}-note" {hint} {problem} /></div>
  {/if}
</div>

<style>
  .check {
    --width: var(--box);
  }

  .switch {
    --width: calc(var(--box) * 2);
  }

  label {
    --pad: var(--space-4);
    display: flex;
    position: relative;
    gap: var(--space-12);
    width: fit-content;
    max-width: 100%;
    margin: calc(var(--space-4) * -1) 0;
    padding: var(--pad) 0;
    cursor: pointer;
  }

  label:has(.unseen) {
    max-width: none;
    margin-inline: calc(var(--space-12) * -1);
    padding-inline: var(--space-12);
  }

  .label {
    min-width: 0;
    overflow-wrap: anywhere;
  }

  .note {
    padding-left: calc(var(--width) + var(--space-12));
  }

  input {
    flex: none;
    width: var(--width);
    margin-top: calc((1lh - var(--height)) / 2);
    height: var(--height);
    border: 1px solid var(--mid);
    appearance: none;
    cursor: inherit;
    transition:
      background-color var(--move-quick) var(--ease),
      border-color var(--move-quick) var(--ease);
  }

  input:checked {
    border-color: currentColor;
    background: currentColor;
  }

  .check input {
    --height: var(--box);
    border-radius: var(--radius-4);
  }

  label > :global(svg) {
    position: absolute;
    top: calc(var(--pad) + (1lh - var(--box)) / 2);
    left: auto;
    color: var(--void);
    opacity: 0;
    pointer-events: none;
    transition: opacity var(--move-quick) var(--ease);
  }

  .check input:checked + :global(svg) {
    opacity: 1;
  }

  .switch input {
    --height: var(--space-16);
    border-radius: var(--radius-40);
  }

  .switch input::before {
    display: block;
    width: var(--space-8);
    height: var(--space-8);
    margin: calc((var(--space-16) - var(--space-8)) / 2 - 1px);
    border-radius: 50%;
    background: var(--mid);
    content: '';
    transition:
      translate var(--move-quick) var(--ease),
      background-color var(--move-quick) var(--ease);
  }

  .switch input:checked::before {
    background: var(--void);
    translate: var(--space-12);
  }

  .switch label {
    color: var(--soft);
    transition: color var(--move-quick) var(--ease);
  }

  .switch label:has(:checked),
  .switch label:hover {
    color: var(--near);
  }

  label:has(:disabled),
  .switch label:has(:disabled) {
    color: var(--mid);
    cursor: default;
  }

  /* room for a finger */
  @media (max-width: 819px) {
    label {
      --pad: var(--space-8);
    }
  }
</style>
