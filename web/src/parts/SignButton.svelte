<script lang="ts">
  import type { HTMLButtonAttributes } from 'svelte/elements';
  import Sign, { type SignName } from './Sign.svelte';

  interface Props extends Omit<HTMLButtonAttributes, 'children'> {
    sign: SignName;
    label: string;
  }

  let { sign, label, ...rest }: Props = $props();
</script>

<button {...rest} type="button" data-control="sign" aria-label={label} title={label}>
  <Sign name={sign} />
</button>

<style>
  button {
    display: grid;
    flex: none;
    width: var(--control);
    height: var(--control);
    place-items: center;
    border-radius: 50%;
    color: var(--soft);
    transition:
      color var(--move-quick) var(--ease),
      background-color var(--move-quick) var(--ease);
  }

  button:hover {
    background: var(--line);
    color: var(--near);
  }

  button:disabled {
    background: none;
    color: var(--mid);
    cursor: default;
  }
</style>
