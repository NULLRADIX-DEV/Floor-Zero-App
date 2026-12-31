<script lang="ts">
  import Button from '../../parts/Button.svelte';
  import Meter from '../../parts/Meter.svelte';
  import SignButton from '../../parts/SignButton.svelte';
  import { size } from '../../parts/size';
  import type { Attachment } from './draft.svelte';

  interface Props {
    files: readonly Attachment[];
    onremove: (key: string) => void;
  }

  let { files, onremove }: Props = $props();
</script>

{#if files.length}
  <ul aria-label="Anhänge">
    {#each files as file (file.key)}
      <li>
        <div>
          {#if !file.id && !file.problem}
            <Meter label={file.name} value={file.progress} />
          {:else}
            <p>{file.name} <span class="size">{size(file.size)}</span></p>
          {/if}
          {#if file.problem}<p class="problem" role="alert">{file.problem}</p>{/if}
          {#if file.retry}<Button tone="plain" onclick={file.retry}>Noch einmal</Button>{/if}
        </div>
        <SignButton sign="close" label="{file.name} entfernen" onclick={() => onremove(file.key)} />
      </li>
    {/each}
  </ul>
{/if}

<style>
  ul {
    max-height: calc(var(--control) * 6);
    margin-bottom: var(--space-4);
    padding: 0;
    overflow: auto;
    position: relative;
    list-style: none;
    font-size: var(--text-13);
  }

  li {
    display: flex;
    align-items: start;
    gap: var(--space-8);
  }

  li > div {
    flex: 1;
    min-width: 0;
    overflow-wrap: anywhere;
  }

  li > div > :global(button) {
    margin-left: calc(var(--space-16) * -1);
  }

  .size {
    color: var(--mid);
  }

  .problem {
    color: var(--soft);
  }
</style>
