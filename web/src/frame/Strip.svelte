<script lang="ts">
  import { live } from '../api/live.svelte';
  import { storedSecret } from '../api/secret';
  import { ridesAlong } from '../motion/aside.svelte';
  import { appear } from '../motion/appear';
  import Button from '../parts/Button.svelte';
  import Sign from '../parts/Sign.svelte';
  import SignButton from '../parts/SignButton.svelte';
  import { clock } from '../parts/clock';
  import RadioOff from '../radio/Off.svelte';
  import { officeLost, stageStatus } from '../stage/stageStatus.svelte';
  import { late } from '../parts/late';
  import { failed as sentence, failures } from '../parts/failures';
  import { when } from '../parts/when';
  import { announce } from './announce.svelte';
  import { layout } from './layout.svelte';
  import StopStrip from './StopStrip.svelte';

  interface Trouble {
    text: string;
    link?: boolean; // the connection itself
    action?: { text: string; onclick: () => void };
    dismiss?: () => void; // closed for good
  }

  const restarted =
    'Floor Zero wurde neu gestartet. Die Arbeit läuft weiter, dieses Fenster gehört zum alten Start. Nimm das neue Fenster.';
  const outside = 'Dieses Fenster hat keinen Zugang. Öffne Floor Zero in einem neuen Fenster.';
  const gone = 'Floor Zero antwortet nicht. Wurde es neu gestartet, öffne ein neues Fenster.';
  const broken = 'Verbindung unterbrochen. Floor Zero versucht es weiter.';
  const unfit = 'Die Datenbank passt noch nicht zu dieser Version.';

  let failed = $state<string | null>(null);
  let wasBroken = false;
  let closed = $state<string | null>(null);

  let adapting = $state(false);

  async function adapt(): Promise<void> {
    adapting = true;
    failed = null;
    try {
      await live.call('settings.apply', {});
    } catch (error) {
      failed = sentence(failures.apply)(error);
    } finally {
      adapting = false;
    }
  }

  // another day is only a date, the time belongs to it
  function at(since: Date): string {
    const day = when(since, clock.now);
    return day.endsWith('.') ? `${day} ${when(since, since)}` : day;
  }

  function noDatabase(since: string): string {
    const stand = live.section('people').size
      ? ` Du siehst den Stand von ${at(new Date(since))}.`
      : '';
    return `Die Datenbank antwortet nicht.${stand} Laufende Arbeit geht weiter, Neues startet erst mit Verbindung.`;
  }

  // the worst first, what the host said before a break is old
  function worst(): Trouble | null {
    // without a secret this window never was in, so nothing is known about a restart
    if (live.status === 'closed')
      return { text: storedSecret() === null ? outside : restarted, link: true };
    if (live.goneFor) return { text: gone, link: true };
    if (live.lostFor) return { text: broken, link: true };
    const host = [...live.section('host').values()][0];
    if (host?.phase === 'blocked') return { text: host.message };
    if (host?.phase === 'noDatabase') return { text: noDatabase(host.since) };
    if (host?.phase === 'needsUpdate')
      return { text: failed ?? unfit, action: { text: 'Jetzt anpassen', onclick: adapt } };
    const stuck = live.problem ? { text: live.problem } : null;
    if (stuck && stuck.text !== closed) return stuck;
    const told = late.newest;
    if (told) return { text: told.text, dismiss: () => late.close(told.key) };
    if (stageStatus.phase === 'failed' && !stageStatus.told)
      return { text: officeLost, dismiss: () => (stageStatus.told = true) };
    return stuck;
  }

  const trouble = $derived(worst());

  // a closed strip comes again with the next trouble
  $effect(() => {
    if (!trouble) closed = null;
  });

  $effect(() => {
    if (trouble?.link) {
      wasBroken = true;
      announce(trouble.text);
    } else if (wasBroken && live.status === 'live') {
      wasBroken = false;
      announce('Verbindung wieder da.');
    }
  });
</script>

<div
  class="place"
  style:right="{layout.dockSpace}px"
  bind:clientHeight={layout.stripSpace}
  {@attach ridesAlong(() => layout.dockSpace, 0.5)}
>
  <StopStrip />
  <RadioOff />
  {#if trouble && trouble.text !== closed}
    <div class="strip" transition:appear>
      <Sign name="trouble" />
      <span>{trouble.text}</span>
      {#if trouble.action}
        <Button busy={adapting} onclick={trouble.action.onclick}>{trouble.action.text}</Button>
      {:else}
        <SignButton
          sign="close"
          label="Hinweis schließen"
          onclick={trouble.dismiss ?? (() => (closed = trouble.text))}
        />
      {/if}
    </div>
  {/if}
</div>

<style>
  .place {
    display: flex;
    position: fixed;
    z-index: var(--layer-strip);
    top: var(--head);
    left: 0;
    flex-direction: column;
    align-items: center;
    gap: var(--space-8);
    padding: 0 var(--margin);
    pointer-events: none;
  }

  .strip {
    display: flex;
    align-items: center;
    gap: var(--space-12);
    min-height: var(--field);
    padding: var(--space-4) var(--space-4) var(--space-4) var(--space-16);
    padding-right: var(--space-16);
    border: 1px solid var(--edge);
    border-radius: var(--radius-40);
    background: var(--void);
    font-size: var(--text-13);
    pointer-events: auto;
    overflow-wrap: anywhere;
  }

  .strip:has(:global(button)) {
    padding-right: var(--space-4);
  }

  @media (max-width: 819px) {
    .place > :global(:first-child) {
      margin-top: var(--space-8);
    }

    .place > :global(:last-child) {
      margin-bottom: var(--space-8);
    }
  }

  @media (max-width: 479px) {
    .strip:has(:global([data-control='quiet'])) {
      display: grid;
      grid-template-columns: auto minmax(0, 1fr);
      justify-items: start;
      align-self: stretch;
      padding: var(--space-12) var(--space-16);
      border-radius: var(--radius-12);
    }

    .strip > :global([data-control='quiet']) {
      grid-column: 2;
    }
  }
</style>
