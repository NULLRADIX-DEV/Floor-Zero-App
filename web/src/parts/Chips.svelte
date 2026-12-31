<script lang="ts" generics="T extends string | number">
  interface Props {
    label: string;
    hideLabel?: boolean;
    options: readonly { value: T; text: string }[];
    // A list allows several
    chosen: T | T[];
  }

  let { label, hideLabel = false, options, chosen = $bindable() }: Props = $props();

  const id = $props.id();
  const many = $derived(Array.isArray(chosen));
  const isChosen = (value: T) =>
    Array.isArray(chosen) ? chosen.includes(value) : chosen === value;

  function choose(value: T): void {
    if (!Array.isArray(chosen)) chosen = value;
    else if (chosen.includes(value)) chosen = chosen.filter((other) => other !== value);
    else chosen = [...chosen, value];
  }
</script>

<div class="chips" role={many ? 'group' : 'radiogroup'} aria-labelledby={id}>
  <span {id} class={['caption', { unseen: hideLabel }]}>{label}</span>
  {#each options as { value, text } (value)}
    <label>
      <input
        type={many ? 'checkbox' : 'radio'}
        name={id}
        checked={isChosen(value)}
        onchange={() => choose(value)}
      />
      {text}
    </label>
  {/each}
</div>

<style>
  .chips {
    display: flex;
    position: relative;
    flex-wrap: wrap;
    gap: var(--space-8);
  }

  .caption {
    width: 100%;
    margin-bottom: calc(var(--space-4) * -1);
  }

  .caption.unseen {
    width: 1px;
  }

  label {
    position: relative;
    max-width: 100%;
    padding: var(--space-4) var(--space-12);
    border: 1px solid var(--line);
    border-radius: calc(var(--field) / 2);
    color: var(--soft);
    font-size: var(--text-13);
    overflow-wrap: break-word;
    cursor: pointer;
    transition:
      color var(--move-quick) var(--ease),
      border-color var(--move-quick) var(--ease);
  }

  label:hover,
  label:has(:checked) {
    color: var(--near);
  }

  label:has(:checked) {
    border-color: var(--mid);
  }

  input {
    position: absolute;
    inset: 0;
    border-radius: inherit;
    appearance: none;
    cursor: inherit;
  }

  /* room for a finger */
  @media (max-width: 819px) {
    label {
      padding-block: var(--space-8);
    }
  }
</style>
