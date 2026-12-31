<script lang="ts">
  import type { Snippet } from 'svelte';
  import type { HTMLInputAttributes, KeyboardEventHandler } from 'svelte/elements';
  import Note from './Note.svelte';

  interface Props extends Pick<
    HTMLInputAttributes,
    'autocomplete' | 'disabled' | 'inputmode' | 'placeholder' | 'readonly' | 'spellcheck'
  > {
    label: string;
    hideLabel?: boolean;
    value: string;
    hint?: string;
    problem?: string;
    type?: 'text' | 'password' | 'search';
    grows?: boolean;
    onkeydown?: KeyboardEventHandler<HTMLElement>;
    onpaste?: (event: ClipboardEvent) => void;
    end?: Snippet;
  }

  let {
    label,
    hideLabel = false,
    value = $bindable(),
    hint,
    problem,
    type = 'text',
    grows = false,
    end,
    ...rest
  }: Props = $props();

  const id = $props.id();

  const shared = $derived({
    ...rest,
    id,
    'aria-invalid': problem ? ('true' as const) : undefined,
    'aria-describedby': problem || hint ? `${id}-note` : undefined,
  });
</script>

<div class="field">
  <label for={id} class={['caption', { unseen: hideLabel }]}>{label}</label>
  <div class={['pill', { problem, grows }]}>
    {#if grows}
      <textarea {...shared} rows="1" bind:value></textarea>
    {:else}
      <input {...shared} {...{ type }} bind:value />
    {/if}
    {@render end?.()}
  </div>
  <Note id="{id}-note" {hint} {problem} />
</div>

<style>
  .field {
    display: grid;
    position: relative;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-4);
  }

  .pill {
    padding-right: calc((var(--field) - var(--control)) / 2 - 1px);
    transition: border-color var(--move-quick) var(--ease);
  }

  .pill > :global(button) {
    margin-block: calc((var(--field) - var(--control)) / 2 - 1px);
  }

  .grows {
    align-items: end;
  }

  .pill.problem {
    border-color: var(--mid);
  }

  .pill:has(:global(input:focus, textarea:focus)) {
    border-color: var(--near);
  }

  input,
  textarea {
    flex: 1;
    min-width: 0;
    padding: calc((var(--field) - 1lh) / 2 - 1px) var(--space-16);
    border: 0;
    outline: 0;
    background: none;
    text-overflow: ellipsis;
  }

  textarea {
    max-height: calc(8lh + var(--space-20));
    field-sizing: content;
    resize: none;
    overflow-wrap: anywhere;
  }

  input:disabled,
  input:read-only,
  textarea:disabled {
    color: var(--mid);
  }

  input::-webkit-search-cancel-button {
    display: none;
  }
</style>
