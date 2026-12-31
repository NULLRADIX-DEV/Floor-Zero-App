<script lang="ts">
  import { escapeCloses } from '../../parts/escape';
  import Field from '../../parts/Field.svelte';
  import FormButtons from '../../parts/FormButtons.svelte';

  interface Props {
    text?: string;
    busy: boolean;
    problem?: string;
    onsave: () => void;
    onclose: () => void;
  }

  let { text = $bindable(''), busy, problem, onsave, onclose }: Props = $props();

  function press(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
      event.preventDefault();
      onsave();
    }
  }

  function focus(box: HTMLElement): void {
    box.querySelector('textarea')!.focus();
  }
</script>

<div {@attach focus} {@attach escapeCloses(onclose)}>
  <Field
    label="Anmerkung"
    hideLabel
    placeholder="Was soll anders sein?"
    grows
    bind:value={text}
    onkeydown={press}
  />
  <FormButtons action="Merken" onaction={onsave} oncancel={onclose} {busy} {problem} />
</div>

<style>
  div {
    display: grid;
    gap: var(--space-8);
    margin-top: var(--space-8);
  }
</style>
