<script module lang="ts">
  import type { MenuEntry } from '../../parts/Menu.svelte';
  import { officeControls } from './officeState.svelte';

  const label = 'Nachrichten';

  export const streamEntries = (): MenuEntry[] => [
    {
      text: label,
      note: officeControls.streams ? 'an' : 'aus',
      onclick: () => officeControls.stream(!officeControls.streams),
    },
  ];
</script>

<script lang="ts">
  import Switch from '../../parts/Switch.svelte';
</script>

<div>
  <Switch {label} bind:checked={() => officeControls.streams, (on) => officeControls.stream(on)} />
</div>

<style>
  div {
    flex: none;
    white-space: nowrap;
  }
</style>
