<script lang="ts">
  import { onDestroy, tick, untrack } from 'svelte';
  import { live } from '../api/live.svelte';
  import type { SaveOfficeRequest } from '../api/types.gen';
  import { announce } from '../frame/announce.svelte';
  import { layout } from '../frame/layout.svelte';
  import { standsOn } from '../journeys/places.svelte';
  import { appear } from '../motion/appear';
  import type { MountOffice } from '../office/office';
  import Loading from '../office/ui/Loading.svelte';
  import { officeControls } from '../office/ui/officeState.svelte';
  import { radio } from '../radio/radio.svelte';
  import { OfficeSaver } from './officeSaver';
  import { loadOffice, openOfficeStage, type LoadOffice, type OfficeStage } from './officeStage';
  import { mountPlaceholder } from './placeholder/mount';
  import type { MountStage, Stage, StageTarget } from './stage';
  import { officeLost, stageStatus } from './stageStatus.svelte';

  // a caller with a plan of its own gets no office unless it asks for one
  let { mount, office }: { mount?: MountStage; office?: LoadOffice | null } = $props();

  const load = untrack(() => (office === undefined ? (mount ? null : loadOffice) : office));
  const untouched: SaveOfficeRequest = { style: 'solid', messages: true, volume: 0.5 };

  let plan = $state.raw<Stage>();
  let drawn = $state.raw<OfficeStage>();
  let mountOffice = $state.raw<MountOffice>();
  let place = $state<HTMLElement>();
  let isKnown = $state(false);
  let hidden = $state(document.hidden);
  let saver: OfficeSaver | undefined;
  // chosen before the stored settings were there
  let early: Partial<SaveOfficeRequest> = {};

  untrack(() => (stageStatus.phase = load ? 'loading' : 'plan'));

  const motion = $derived([...live.section('host').values()][0]?.motion ?? true);
  // the person the talk is with, a chat without one moves nothing
  const target = $derived.by((): StageTarget | null => {
    const asked = layout.chat?.target;
    return asked && live.section('people').has(asked.id) ? asked : null;
  });

  const chosen = () => ({ style: officeControls.view, messages: officeControls.streams });

  function keep(part: Partial<SaveOfficeRequest>): void {
    if (saver) saver.change(part);
    else early = { ...early, ...part };
  }

  if (load) {
    officeControls.onchange = () => keep(chosen());
    radio.onvolume = (volume) => keep({ volume });
  }

  // the settings are read once, what the CEO chose meanwhile wins
  function readSettings(): void {
    const stored = live.section('office').get('office');
    const kept: SaveOfficeRequest = stored
      ? { style: stored.style, messages: stored.messages, volume: stored.volume }
      : untouched;
    saver = new OfficeSaver((change) => live.call('office.save', change), kept);
    const { style, messages, volume } = { ...kept, ...early };
    radio.restore(volume);
    officeControls.restore({ view: style, streams: messages });
    saver.change(early);
  }

  $effect(() => {
    if (!load || isKnown || !live.section('host').size) return;
    untrack(readSettings);
    isKnown = true;
  });

  $effect(() => {
    if (!load) return;
    let isGone = false;
    load().then(
      (code) => {
        if (!isGone) mountOffice = code.mountOffice;
      },
      (error) => {
        if (isGone) return;
        console.error(error);
        fail();
      },
    );
    return () => void (isGone = true);
  });

  $effect(() => {
    if (!mountOffice || !place || !isKnown) return;
    const [mountNow, at] = [mountOffice, place];
    const made = untrack(() =>
      openOfficeStage(mountNow, at, motion, {
        ready: () => arrive(made),
        failed: fail,
        picked: (picked) => layout.openTalk(picked),
      }),
    );
    drawn = made;
    return () => {
      drawn = undefined;
      made.destroy();
    };
  });

  function arrive(made: OfficeStage): void {
    // the plan loses the focus when it starts to leave
    const focused = document.activeElement?.closest('.plan') ? document.activeElement.id : '';
    stageStatus.officeKeys = made.keys;
    stageStatus.phase = 'ready';
    if (focused)
      void tick().then(() => place?.querySelector<HTMLElement>(`#${CSS.escape(focused)}`)?.focus());
  }

  function fail(): void {
    stageStatus.officeKeys = [];
    stageStatus.phase = 'failed';
    announce(officeLost);
  }

  onDestroy(() => {
    saver?.close();
    if (load) officeControls.onchange = radio.onvolume = undefined;
    stageStatus.phase = 'plan';
    stageStatus.officeKeys = [];
  });

  function mountPlan(host: HTMLElement): () => void {
    const made = untrack(() =>
      (mount ?? mountPlaceholder)(host, (picked) => layout.openTalk(picked)),
    );
    plan = made;
    return () => {
      if (plan === made) plan = undefined;
      made.destroy();
    };
  }

  // one effect for each thing and each stage: the plan that leaves moves no camera
  $effect(() => {
    const people = [...live.section('people').values()];
    plan?.update(
      people.map(({ id, name, role, activity, doing }) => ({ id, name, role, activity, doing })),
    );
  });
  $effect(() => plan?.cover(layout.cover));
  $effect(() => {
    const [stage, to] = [plan, target];
    untrack(() => stage?.look(to));
  });
  $effect(() => plan?.pause(hidden));

  $effect(() => drawn?.cover(layout.cover));
  $effect(() => {
    const [stage, to] = [drawn, target];
    untrack(() => stage?.look(to));
  });
  $effect(() => drawn?.pause(hidden));
  $effect(() => drawn?.motion(motion));

  // where the journeys find persons and desks
  $effect(() => standsOn(stageStatus.phase === 'ready' ? drawn : plan));
</script>

<svelte:document onvisibilitychange={() => (hidden = document.hidden)} />

<div
  class={['stage', { squeezed: layout.squeezed }]}
  role="region"
  aria-label="Büro"
  inert={layout.covers || layout.squeezed}
>
  {#if stageStatus.phase !== 'ready'}
    <div class="layer plan" out:appear={{ y: 0 }} {@attach mountPlan}></div>
  {/if}
  {#if load && stageStatus.phase !== 'failed'}
    <div
      class={['layer', 'office', { ready: stageStatus.phase === 'ready' }]}
      inert={stageStatus.phase !== 'ready'}
      bind:this={place}
    ></div>
  {/if}
</div>
<Loading ready={stageStatus.phase !== 'loading' || !isKnown} />

<style>
  .stage {
    position: fixed;
    z-index: var(--layer-stage);
    inset: 0;
  }

  /* goes once the sheet has arrived, comes back at once */
  .squeezed {
    visibility: hidden;
    transition: visibility var(--move-slow) var(--ease);
  }

  .layer {
    position: absolute;
    inset: 0;
  }

  .office {
    opacity: 0;
    transition: opacity var(--move-slow) var(--ease);
  }

  .ready {
    opacity: 1;
  }
</style>
