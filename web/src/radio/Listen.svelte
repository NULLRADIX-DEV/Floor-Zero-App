<script lang="ts">
  import { live } from '../api/live.svelte';
  import { handOn } from '../office/ui/focus';
  import { appear } from '../motion/appear';
  import Button from '../parts/Button.svelte';
  import Say from '../parts/Say.svelte';
  import Slider from '../parts/Slider.svelte';
  import { radio } from './radio.svelte';

  interface Props {
    person: string | null;
  }

  let { person }: Props = $props();

  const nameOf = (id: string | null) =>
    id === null ? undefined : live.section('people').get(id)?.name.split(' ')[0];

  const listenable = $derived(nameOf(person) !== undefined);
  const here = $derived(radio.heard !== null && radio.heard === person);
  // away from the person the radio takes one line
  const notes = { loading: 'verbindet ...', trouble: 'antwortet nicht', playing: '', silent: '' };
  const words = $derived(
    here && radio.state !== 'loading' ? radio.station?.words : notes[radio.state],
  );

  // who has left the company hears nothing any more
  $effect(() => {
    const people = live.section('people');
    if (radio.heard && people.size && !people.has(radio.heard)) radio.stop();
  });

  // the focus moves on before the button goes
  function off(): void {
    handOn();
    radio.stop();
  }

  function again(): void {
    handOn();
    radio.play(radio.heard!);
  }

  // a pointer leaves the slider, else W, A, S and D would stay with it
  const leave = () => (document.activeElement as HTMLElement | null)?.blur();
</script>

{#if radio.station && radio.heard}
  <div class={['radio', { here }]} transition:appear>
    <p>
      {nameOf(radio.heard)} hört
      <a href={radio.station.page} target="_blank" rel="noreferrer">{radio.station.name}</a>
      <span class="words" role="status">{words}</span>
    </p>
    {#if here}
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <div class="volume" onpointerup={leave}>
        <Slider
          label="Lautstärke"
          from={0}
          to={1}
          words={['sehr leise', 'leise', 'mittel', 'laut', 'sehr laut']}
          bind:value={() => radio.volume, (volume) => radio.turn(volume)}
        />
      </div>
      {#if radio.state === 'trouble'}
        <div class="trouble">
          <Say
            kind="trouble"
            text="Der Sender antwortet nicht."
            action={{ text: 'Noch einmal', onclick: again }}
          />
        </div>
      {/if}
    {:else}
      <Button tone="plain" onclick={off}>Aus</Button>
    {/if}
  </div>
{/if}
{#if listenable}
  <Button tone="plain" onclick={() => (here ? radio.stop() : radio.play(person!))}>
    {here ? 'Aus' : 'Mithören'}
  </Button>
{/if}

<style>
  .radio {
    display: flex;
    order: -1;
    /* a line of its own that does not widen the bar */
    width: 0;
    min-width: 100%;
    margin-right: calc(var(--space-4) * -1);
    flex-wrap: wrap;
    align-items: center;
    justify-content: flex-end;
    gap: var(--space-4) var(--space-8);
    padding: var(--space-4) 0;
    color: var(--soft);
    font-size: var(--text-13);
  }

  a {
    color: var(--near);
    text-decoration: underline;
    text-underline-offset: 3px;
  }

  p {
    text-align: right;
  }

  .words {
    color: var(--mid);
    font-size: var(--text-12);
  }

  .here .words {
    display: block;
  }

  .radio:not(.here) .words:not(:empty)::before {
    content: '· ';
  }

  .volume {
    min-width: 0;
    flex: 1 1 110px;
    max-width: 180px;
  }

  .trouble {
    display: flex;
    flex-basis: 100%;
    justify-content: flex-end;
  }

  .trouble > :global(div) {
    display: flex;
    align-items: center;
    gap: var(--space-12);
    padding: 0;
  }
</style>
