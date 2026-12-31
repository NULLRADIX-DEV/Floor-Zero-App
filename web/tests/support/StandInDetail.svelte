<script lang="ts">
  import { layout } from '../../src/frame/layout.svelte';

  let open = $state(false);

  function show(): void {
    layout.detail(layout.front, { title: 'Anleitung', back: () => (open = false) });
    open = true;
  }
</script>

{#if open}
  <p>Einzelheiten</p>
{:else}
  <button id="row" onclick={show}>Anleitung öffnen</button>
{/if}
