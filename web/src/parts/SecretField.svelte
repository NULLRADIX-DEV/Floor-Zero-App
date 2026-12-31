<script lang="ts">
  import { tick } from 'svelte';
  import Button from './Button.svelte';
  import Field from './Field.svelte';

  interface Props {
    label: string;
    isSet: boolean;
    // null leaves the stored one as it is
    value: string | null;
    hint?: string;
    problem?: string;
  }

  let { label, isSet, value = $bindable(), hint, problem }: Props = $props();

  let holder: HTMLElement;
  const isKept = $derived(isSet && value === null);

  async function change(): Promise<void> {
    value = '';
    await tick();
    holder.querySelector('input')!.focus();
  }

  async function keep(): Promise<void> {
    value = null;
    await tick();
    holder.querySelector('button')!.focus();
  }
</script>

<div bind:this={holder}>
  {#if isKept}
    <Field {label} {hint} {problem} value="gespeichert" readonly>
      {#snippet end()}
        <Button tone="plain" aria-label="{label} ändern" onclick={change}>Ändern</Button>
      {/snippet}
    </Field>
  {:else}
    <Field
      {label}
      {hint}
      {problem}
      type="password"
      autocomplete="new-password"
      bind:value={() => value ?? '', (typed) => (value = typed)}
      end={isSet ? unchanged : undefined}
    />
  {/if}
</div>

{#snippet unchanged()}
  <Button tone="plain" aria-label="{label} nicht ändern" onclick={keep}>Nicht ändern</Button>
{/snippet}
