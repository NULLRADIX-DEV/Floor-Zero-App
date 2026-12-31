<script lang="ts">
  import Button from './Button.svelte';
  import Swap from './Swap.svelte';

  let { text }: { text: string } = $props();

  let line: HTMLElement;
  let shown = $state(0);

  async function copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      shown = 1;
    } catch {
      getSelection()?.selectAllChildren(line);
      shown = 2;
    }
  }
</script>

<div class="copy pill">
  <code bind:this={line}>{text}</code>
  <Button tone="plain" onclick={copy} onblur={() => (shown = 0)}>
    <Swap texts={['Kopieren', 'Kopiert', 'Strg + C']} {shown} />
  </Button>
</div>

<style>
  .copy {
    padding: calc((var(--field) - var(--control)) / 2 - 1px);
    padding-left: var(--space-16);
  }

  code {
    flex: 1;
    min-width: 0;
    padding: var(--space-8) 0;
    overflow-wrap: anywhere;
    white-space: pre-wrap;
  }
</style>
