<script lang="ts">
  import type { ChatEntry } from '../../../api/types.gen';
  import Button from '../../../parts/Button.svelte';
  import Card from '../../../parts/Card.svelte';
  import Loading from '../../../parts/Loading.svelte';
  import { isShown } from '../../../parts/preview';
  import { previewLink } from './previewLink.svelte';
  import PreviewDialog from './PreviewDialog.svelte';
  import PreviewMedia from './PreviewMedia.svelte';
  import { size } from '../../../parts/size';

  let { entry }: { entry: ChatEntry } = $props();

  const id = $props.id();
  const preview = $derived(entry.preview!);
  const link = previewLink(() => preview.id);
  let isLarge = $state(false);

  function openWhenSeen(node: Element): () => void {
    const observer = new IntersectionObserver((seen) => {
      if (!seen.some((one) => one.isIntersecting)) return;
      observer.disconnect();
      void link.open();
    });
    observer.observe(node);
    return () => observer.disconnect();
  }
</script>

<Card tone="asks">
  <section aria-labelledby="{id}-title">
    <div>
      <h3 id="{id}-title">{preview.title}</h3>
      <p class="caption">{size(preview.bytes)}</p>
    </div>
    {#if !preview.here}
      <p>Liegt auf {preview.device}.</p>
    {:else if isShown(preview)}
      <!-- one size from the start, so nothing below moves when it arrives -->
      <div class="stage" {@attach openWhenSeen}>
        {#if link.problem}
          <Loading problem={link.problem} onretry={link.open} />
        {:else if link.url}
          <PreviewMedia {preview} url={link.url} onerror={link.broke} />
        {:else}
          <Loading />
        {/if}
      </div>
      <div><Button onclick={() => (isLarge = true)}>Groß ansehen</Button></div>
    {/if}
  </section>
</Card>

{#if isLarge}
  <PreviewDialog {preview} onclose={() => (isLarge = false)} />
{/if}

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
  }

  .stage {
    display: grid;
    aspect-ratio: 16 / 10;
    overflow: auto;
    place-items: stretch;
    border-radius: var(--radius-6);
    background: var(--surface);
  }

  .stage > :global(:is(.empty, .trouble)) {
    place-self: center;
    padding: var(--space-12);
  }
</style>
