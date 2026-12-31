<script lang="ts">
  import { place, type PlaceKey } from '../journeys/places.svelte';
  import { ridesAlong } from '../motion/aside.svelte';
  import StreamSwitch, { streamEntries } from '../office/ui/StreamSwitch.svelte';
  import ViewSwitch, { viewEntries } from '../office/ui/ViewSwitch.svelte';
  import { live } from '../api/live.svelte';
  import { stageStatus } from '../stage/stageStatus.svelte';
  import Button from '../parts/Button.svelte';
  import { clock } from '../parts/clock';
  import Menu from '../parts/Menu.svelte';
  import When from '../parts/When.svelte';
  import { layout } from './layout.svelte';
  import Logo from './Logo.svelte';
  import type { PanelEntry } from './panels';
  import Stop from './Stop.svelte';

  const foldBelow = 1180;
  // beside an open chat the bar gets a little less, it still fits
  const roomBesideChat = 1060;
  // what the view and the messages switch need in the bar
  const switches = 290;
  const roomForSwitches = 780;
  const roomForLabel = 60;

  // switches count while the office is on its way, so nothing moves when it stands
  const free = $derived(layout.width - layout.dockSpace);
  const folded = $derived(
    layout.width < foldBelow ||
      free <
        roomBesideChat + (stageStatus.hasControls ? switches : 0) + (live.label ? roomForLabel : 0),
  );
  const switchesFolded = $derived(layout.width < foldBelow || free < roomForSwitches);

  const isOpen = ({ id, width }: PanelEntry) =>
    width === 'dock' ? layout.chat !== null : layout.sheet === id;

  function toggle(panel: PanelEntry): void {
    if (!isOpen(panel)) layout.openPanel(panel.id);
    else if (panel.width === 'dock') layout.closeChat();
    else layout.closeSheet();
  }

  const placeOf: Record<string, PlaceKey> = { chats: 'chat-nav', todos: 'todo-nav' };

  const note = (badge: number | boolean | undefined) =>
    badge === true ? '•' : badge ? String(badge) : undefined;

  const shown = $derived(
    layout.panels
      .filter((panel) => !panel.quiet)
      .map((panel) => ({ panel, badge: panel.badge?.() })),
  );
  const entries = $derived([
    ...shown.map(({ panel, badge }) => ({
      text: panel.title,
      note: [note(badge), isOpen(panel) && 'offen'].filter(Boolean).join(' · '),
      onclick: () => layout.openPanel(panel.id),
    })),
    ...(stageStatus.hasControls && switchesFolded ? [...viewEntries(), ...streamEntries()] : []),
  ]);
</script>

<header style:right="{layout.dockSpace}px">
  <div class="brand">
    <Logo />
    <div class={['name', { stacked: folded }]}>
      <h1>Floor Zero</h1>
      {#if live.label}<span class="label">{live.label}</span>{/if}
    </div>
  </div>
  <!-- both stay, so the focus can go back to what opened something -->
  {#if layout.panels.length}
    <div class="folded" hidden={!folded} {@attach place('chat-nav')} {@attach place('todo-nav')}>
      <Menu label="Ansichten" {entries}>
        Menü
        {#if shown.some(({ badge }) => badge)}<span class="dot" aria-hidden="true"></span>{/if}
      </Menu>
    </div>
    <nav aria-label="Ansichten" hidden={folded}>
      {#each shown as { panel, badge } (panel.id)}
        <Button
          tone="plain"
          aria-expanded={isOpen(panel)}
          onclick={() => toggle(panel)}
          {@attach place(placeOf[panel.id] ?? null)}
        >
          {panel.title}
          {#if badge === true}
            <span class="dot" aria-hidden="true"></span><span class="unseen">, neu</span>
          {:else if badge}
            <span class="count number">{badge}</span>
          {/if}
        </Button>
      {/each}
    </nav>
  {/if}
  <div class="end" {@attach ridesAlong(() => layout.dockSpace)}>
    {#if stageStatus.hasControls && !switchesFolded}
      <ViewSwitch />
      <StreamSwitch />
    {/if}
    <Stop />
    <span class="clock"><When at={clock.now.toISOString()} /></span>
  </div>
</header>

<style>
  header {
    display: flex;
    position: fixed;
    z-index: var(--layer-head);
    top: 0;
    left: 0;
    align-items: center;
    gap: var(--space-24);
    height: var(--head);
    padding: 0 var(--margin);
    pointer-events: none;
  }

  header > :global(*) {
    pointer-events: auto;
  }

  .brand {
    display: flex;
    align-items: center;
    gap: var(--space-12);
  }

  .name {
    display: flex;
    align-items: baseline;
    gap: var(--space-8);
  }

  .stacked {
    flex-direction: column;
    gap: 0;
  }

  .label {
    color: var(--soft);
    font-size: var(--text-13);
  }

  h1 {
    font-size: var(--text-20);
    white-space: nowrap;
  }

  nav {
    display: flex;
    gap: var(--space-4);
  }

  .folded :global(button),
  nav > :global(button) {
    grid-auto-flow: column;
    align-items: center;
    gap: var(--space-8);
    padding-inline: var(--space-12);
  }

  nav > :global([aria-expanded='true']) {
    background: var(--surface);
    box-shadow: inset 0 0 0 1px var(--line);
    color: var(--near);
  }

  .count {
    color: var(--near);
  }

  .dot {
    width: 5px;
    height: 5px;
    border-radius: 50%;
    background: var(--near);
  }

  .end {
    display: flex;
    align-items: center;
    gap: var(--space-24);
    margin-left: auto;
    color: var(--soft);
    font-size: var(--text-13);
  }

  @media (max-width: 479px) {
    header {
      padding-inline: var(--space-16);
    }

    header,
    .end {
      gap: var(--space-12);
    }
  }
</style>
