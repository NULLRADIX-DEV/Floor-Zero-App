<script lang="ts">
  import Button from '../../src/parts/Button.svelte';
  import Sheet from '../../src/parts/Sheet.svelte';

  let { ondelete }: { ondelete: () => void } = $props();
  let project = $state('');
</script>

<Sheet title={project || 'Projekte'} onclose={() => {}}>
  {#if project}
    <Button onclick={ondelete}>Löschen</Button>
    <Button onclick={ondelete}>Leeren</Button>
  {:else}
    <Button onclick={() => (project = 'acme/shop')}>Öffnen</Button>
  {/if}
</Sheet>
