<script lang="ts">
  import type { PreviewView } from '../../../api/types.gen';

  let {
    preview,
    url,
    large = false,
    onerror,
  }: { preview: PreviewView; url: string; large?: boolean; onerror: () => void } = $props();

  // a page is laid out this wide and then drawn as small as its place
  const pageWidth = 1280;
  let width = $state(0);
</script>

{#if preview.kind === 'picture'}
  <img class={{ large }} src={url} alt={preview.title} {onerror} />
{:else if preview.kind === 'video'}
  <!-- svelte-ignore a11y_media_has_caption -->
  <video
    class={{ large }}
    src={url}
    controls
    preload="metadata"
    aria-label={preview.title}
    {onerror}
  ></video>
{:else}
  <div class={['page', { large }]} bind:clientWidth={width}>
    <!-- scripts run, but without the origin of the app -->
    <iframe
      style:width={large ? undefined : `${pageWidth}px`}
      style:scale={large ? undefined : width / pageWidth}
      src={url}
      title={preview.title}
      sandbox="allow-scripts"
      referrerpolicy="no-referrer"
    ></iframe>
  </div>
{/if}

<style>
  img,
  video,
  iframe {
    display: block;
    width: 100%;
    height: 100%;
    border: 0;
    object-fit: contain;
  }

  img.large,
  video.large {
    height: auto;
    max-height: 70vh;
  }

  .page {
    position: relative;
    overflow: hidden;
  }

  .page > iframe {
    position: absolute;
    top: 0;
    left: 0;
    height: 800px;
    transform-origin: 0 0;
  }

  .page.large {
    height: 70vh;
    border-radius: var(--radius-6);
  }

  .page.large > iframe {
    height: 100%;
  }
</style>
