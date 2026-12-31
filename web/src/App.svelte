<script lang="ts">
  import { onMount, untrack } from 'svelte';
  import './look/base.css';
  import { live } from './api/live.svelte';
  import ChatLine from './frame/ChatLine.svelte';
  import Dock from './frame/Dock.svelte';
  import Header from './frame/Header.svelte';
  import { heldBy, keyFor, keys, withOffice } from './frame/keys';
  import { layout } from './frame/layout.svelte';
  import Numbers from './frame/Numbers.svelte';
  import { panels as found, type PanelEntry } from './frame/panels';
  import { ringOnlyByKey } from './frame/ring';
  import SheetHost from './frame/SheetHost.svelte';
  import Speaker from './frame/Speaker.svelte';
  import Strip from './frame/Strip.svelte';
  import { watchJourneys } from './journeys/journeys.svelte';
  import Flights from './motion/Flights.svelte';
  import { setMotion } from './motion/timing';
  import Acts from './office/ui/Acts.svelte';
  import Greeting from './office/ui/Greeting.svelte';
  import Trail from './office/ui/Trail.svelte';
  import { writingFields } from './parts/fields';
  import Listen from './radio/Listen.svelte';
  import type { LoadOffice } from './stage/officeStage';
  import StageHost from './stage/StageHost.svelte';
  import type { MountStage } from './stage/stage';
  import { stageStatus } from './stage/stageStatus.svelte';
  import { changeFigure } from './views/figure/draft.svelte';

  interface Props {
    panels?: readonly PanelEntry[];
    mount?: MountStage;
    office?: LoadOffice | null;
  }

  let { panels = found, mount, office }: Props = $props();

  layout.panels = untrack(() => panels);

  const host = $derived([...live.section('host').values()][0]);
  const phase = $derived(host?.phase);

  $effect(() => {
    if (host) setMotion(host.motion);
  });
  // the setup opens by itself
  $effect(() => {
    if (phase === 'needsSetup') untrack(() => layout.openPanel('settings'));
  });

  onMount(ringOnlyByKey);
  watchJourneys();

  // the chat line, or the chat where one is open or the line lies covered
  function write(): void {
    if (layout.chat || layout.coversFoot) layout.write();
    else document.querySelector<HTMLElement>('footer [data-write] input')?.focus();
  }

  const bindings = $derived(withOffice(stageStatus.officeKeys));
  const isDrawn = $derived(stageStatus.phase === 'ready');

  // an open part first, then an empty field lets go, then the office steps out
  function close(): void {
    if (layout.close()) return;
    const field = document.activeElement as HTMLInputElement | null;
    if (field?.matches(writingFields) && !field.value) field.blur();
    else stageStatus.officeKeys.find(({ key }) => key === 'Escape')?.run(true);
  }

  function press(event: KeyboardEvent): void {
    const inDialog = document.querySelector('dialog[open]') !== null;
    const binding = keyFor(event, inDialog, layout.covers ? keys : bindings);
    if (!binding) return;
    event.preventDefault();
    binding.run({ show: (id) => layout.openPanel(id), write, close }, true);
  }

  // a held key is let go whatever is open
  function release(event: KeyboardEvent): void {
    heldBy(event, bindings)?.run({ show: (id) => layout.openPanel(id), write, close }, false);
  }
</script>

<svelte:window
  bind:innerWidth={layout.width}
  bind:innerHeight={layout.height}
  onkeydown={press}
  onkeyup={release}
/>

<!-- the head first, so Tab reaches it before the people -->
<Header />
{#if isDrawn}<Trail />{/if}
<StageHost {mount} {office} />
<div class="shade"></div>
<main>
  <SheetHost />
  <Dock />
</main>
<footer inert={layout.coversFoot} style:right="calc({layout.dockSpace}px + var(--margin))">
  <Numbers />
  <ChatLine />
</footer>
{#if isDrawn}<Greeting />{/if}
{#if isDrawn || stageStatus.phase === 'failed'}
  {#snippet listening(person: string | null)}<Listen {person} />{/snippet}
  <Acts drawn={isDrawn} onfigure={changeFigure} {listening} />
{/if}
<Strip />
<Speaker />
<Flights />

<style>
  footer {
    display: grid;
    position: fixed;
    z-index: var(--layer-foot);
    bottom: var(--space-20);
    left: var(--margin);
    grid-template-columns: 1fr minmax(0, 560px) 1fr;
    align-items: end;
    gap: var(--space-24);
    pointer-events: none;
  }

  footer > :global(*) {
    grid-row: 1;
    pointer-events: auto;
  }

  footer > :global(dl) {
    grid-column: 1;
    justify-self: start;
    pointer-events: none;
  }

  footer > :global(form) {
    grid-column: 2;
  }

  @media (max-width: 819px) {
    footer {
      grid-template-columns: minmax(0, 1fr);
      gap: var(--space-12);
    }

    footer > :global(*) {
      grid-column: 1;
      grid-row: auto;
    }

    footer > :global(form) {
      grid-column: 1;
    }
  }
</style>
