<script module lang="ts">
  export interface LineProblem {
    entry: number | null;
    text: string;
  }
</script>

<script lang="ts">
  import { tick, untrack } from 'svelte';
  import { appear } from '../motion/appear';
  import { shift } from '../motion/shift';
  import Button from './Button.svelte';
  import Field from './Field.svelte';
  import { guardLastClick } from './guard';
  import Note from './Note.svelte';
  import SignButton from './SignButton.svelte';

  interface Props {
    label: string;
    value: readonly string[];
    hint?: string;
    problem?: string | readonly LineProblem[];
    add?: string;
    placeholder?: string;
  }

  let {
    label,
    value = $bindable(),
    hint,
    problem = [],
    add = 'Hinzufügen',
    placeholder,
  }: Props = $props();

  const id = $props.id();
  let list: HTMLElement;

  let nextKey = 0;
  const keys: number[] = [];
  const keyOf = (index: number) => (keys[index] ??= nextKey++);

  // By key, so a problem stays at its line when another one goes
  const problems = $derived.by(() => {
    const told = typeof problem === 'string' ? [{ entry: null, text: problem }] : problem;
    return untrack(
      () =>
        new Map(
          told.map(({ entry, text }) => [
            entry !== null && entry in value ? keyOf(entry) : null,
            text,
          ]),
        ),
    );
  });
  async function change(at: number, removed: number, ...added: string[]): Promise<void> {
    keys.splice(at, removed, ...added.map(() => nextKey++));
    value = value.toSpliced(at, removed, ...added);
    await tick();
  }

  function focusLine(index: number): void {
    const lines = list.querySelectorAll<HTMLElement>('li:not([inert]) input');
    (lines[index] ?? list.querySelector<HTMLElement>(':scope > button'))?.focus();
  }

  async function insert(at: number): Promise<void> {
    await change(at, 0, '');
    focusLine(at);
  }

  async function remove(at: number): Promise<void> {
    guardLastClick();
    await change(at, 1);
    focusLine(Math.min(at, value.length - 1));
  }

  async function handleKey(event: KeyboardEvent, index: number): Promise<void> {
    if (event.key === 'Enter' && !event.isComposing) {
      event.preventDefault();
      if (!event.repeat) await insert(index + 1);
    } else if (
      event.key === 'Backspace' &&
      !event.repeat &&
      value[index] === '' &&
      value.length > 1
    ) {
      event.preventDefault();
      await change(index, 1);
      focusLine(Math.max(0, index - 1));
    }
  }

  async function paste(event: ClipboardEvent, index: number): Promise<void> {
    const [first, ...more] = (event.clipboardData?.getData('text') ?? '')
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter((line) => line !== '');
    if (first === undefined || more.length === 0) return;

    event.preventDefault();
    const { selectionStart, selectionEnd, value: text } = event.target as HTMLInputElement;
    const joined = text.slice(0, selectionStart!) + first + text.slice(selectionEnd!);
    value = value.with(index, joined);
    await change(index + 1, 0, ...more);
    focusLine(index + more.length);
  }
</script>

<div
  class="list"
  role="group"
  aria-labelledby="{id}-label"
  aria-describedby={problems.has(null) || hint ? `${id}-note` : undefined}
  bind:this={list}
>
  <span id="{id}-label" class="caption">{label}</span>
  <ul>
    {#each value as text, index (keyOf(index))}
      <li animate:shift transition:appear>
        <Field
          label="{label} {index + 1}"
          hideLabel
          {placeholder}
          problem={problems.get(keyOf(index))}
          bind:value={() => text, (changed) => (value = value.with(index, changed))}
          onkeydown={(event) => handleKey(event, index)}
          onpaste={(event) => paste(event, index)}
        >
          {#snippet end()}
            <SignButton
              sign="close"
              label="{label} {index + 1} entfernen"
              onclick={() => remove(index)}
            />
          {/snippet}
        </Field>
      </li>
    {/each}
  </ul>
  <Button onclick={() => insert(value.length)}>{add}</Button>
  <Note id="{id}-note" {hint} problem={problems.get(null)} />
</div>

<style>
  .list {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    justify-items: start;
    gap: var(--space-8);
  }

  .caption {
    margin-bottom: calc(var(--space-4) * -1);
  }

  ul {
    display: grid;
    position: relative;
    grid-template-columns: minmax(0, 1fr);
    justify-self: stretch;
    gap: var(--space-8);
    padding: 0;
    list-style: none;
  }

  ul:empty {
    display: none;
  }
</style>
