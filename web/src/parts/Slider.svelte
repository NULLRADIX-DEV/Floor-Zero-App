<script lang="ts">
  interface Props {
    label: string;
    value: number;
    from: number;
    to: number;
    // from the low end to the high one, in equal steps
    words: readonly string[];
  }

  let { label, value = $bindable(), from, to, words }: Props = $props();

  const id = $props.id();
  // a value out of the range counts as its end
  const part = $derived(Math.min(1, Math.max(0, (value - from) / (to - from))));
  const word = $derived(words[Math.min(words.length - 1, Math.floor(part * words.length))]);
</script>

<div class="slider">
  <label for={id} class="caption">{label}</label>
  <span class="word" aria-hidden="true">{word}</span>
  <input
    {id}
    type="range"
    min={from}
    max={to}
    step="0.01"
    aria-valuetext="{word}, {Math.round(part * 100)} %"
    bind:value
  />
</div>

<style>
  .slider {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    align-items: baseline;
    column-gap: var(--space-12);
  }

  .word {
    color: var(--mid);
    font-size: var(--text-12);
  }

  input {
    grid-column: 1 / -1;
    width: 100%;
    height: var(--space-24);
    appearance: none;
    background: none;
    cursor: pointer;
  }

  input::-webkit-slider-runnable-track {
    height: 1px;
    background: var(--far);
  }

  input::-webkit-slider-thumb {
    width: var(--box);
    height: var(--box);
    margin-top: calc(var(--box) / -2);
    appearance: none;
    border-radius: 50%;
    background: var(--near);
  }

  input::-moz-range-track {
    height: 1px;
    background: var(--far);
  }

  input::-moz-range-thumb {
    width: var(--box);
    height: var(--box);
    border: 0;
    border-radius: 50%;
    background: var(--near);
  }
</style>
