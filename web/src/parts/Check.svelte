<script lang="ts">
  import Toggle, { type ToggleProps } from './Toggle.svelte';

  let { checked = $bindable(), ...rest }: ToggleProps = $props();
</script>

<Toggle {...rest} kind="check" bind:checked />
