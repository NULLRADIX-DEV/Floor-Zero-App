<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import { lookRanges } from '../../office/figure/look';
  import { ceoId, type Extra, type Hair, type Top } from '../../office/state';
  import Button from '../../parts/Button.svelte';
  import Chips from '../../parts/Chips.svelte';
  import Loading from '../../parts/Loading.svelte';
  import Note from '../../parts/Note.svelte';
  import Nothing from '../../parts/Nothing.svelte';
  import Slider from '../../parts/Slider.svelte';
  import { changing, draftOf } from './draft.svelte';

  const hairs: { value: Hair; text: string }[] = [
    { value: 'short', text: 'Kurz' },
    { value: 'long', text: 'Lang' },
    { value: 'curly', text: 'Locken' },
    { value: 'bun', text: 'Dutt' },
    { value: 'pony', text: 'Zopf' },
    { value: 'cap', text: 'Kappe' },
    { value: 'scarf', text: 'Kopftuch' },
    { value: 'bald', text: 'Glatze' },
  ];
  const tops: { value: Top; text: string }[] = [
    { value: 'shirt', text: 'Hemd' },
    { value: 'tee', text: 'T-Shirt' },
    { value: 'hoodie', text: 'Hoodie' },
    { value: 'sweater', text: 'Pullover' },
    { value: 'blazer', text: 'Sakko' },
  ];
  const extras: { value: Extra; text: string }[] = [
    { value: 'none', text: 'Nichts' },
    { value: 'glasses', text: 'Brille' },
    { value: 'beard', text: 'Bart' },
    { value: 'phones', text: 'Kopfhörer' },
  ];
  const tones = ['sehr dunkel', 'dunkel', 'mittel', 'hell', 'sehr hell'];
  const widths = ['sehr schmal', 'schmal', 'mittel', 'breit', 'sehr breit'];

  const uid = $props.id();
  const saveId = `${uid}-save`;
  // where the focus goes when the pressed button is gone or off
  const toSave = () => document.getElementById(saveId)?.focus();

  const id = $derived(changing.id);
  const person = $derived(
    id === ceoId ? { name: 'Deine Figur', title: '', role: ceoId } : live.section('people').get(id),
  );
  const role = $derived(live.fresh ? person?.role : undefined);
  // the choice outlives every change of the data, only another figure starts anew
  const draft = $derived.by(() => {
    const [of, as] = [id, role];
    return as === undefined ? null : untrack(() => draftOf(of, as));
  });

  $effect(() => {
    const shown = draft;
    if (!shown) return;
    untrack(() => shown.show());
    return () => shown.drop();
  });
  $effect(() => draft?.hear());
</script>

{#if draft && person}
  {#key draft}
    <p class="who">
      <strong>{person.name}</strong>
      {#if person.title}<span>{person.title}</span>{/if}
    </p>
    <div class="fields">
      <Chips
        label="Haare"
        options={hairs}
        bind:chosen={() => draft.look.hair, (hair) => draft.set({ hair: hair as Hair })}
      />
      <Slider
        label="Haarfarbe"
        {...lookRanges.hairTone}
        words={tones}
        bind:value={() => draft.look.hairTone, (hairTone) => draft.set({ hairTone })}
      />
      <Slider
        label="Haut"
        {...lookRanges.skin}
        words={tones}
        bind:value={() => draft.look.skin, (skin) => draft.set({ skin })}
      />
      <Chips
        label="Kleidung"
        options={tops}
        bind:chosen={() => draft.look.top, (top) => draft.set({ top: top as Top })}
      />
      <Slider
        label="Ton der Kleidung"
        {...lookRanges.cloth}
        words={tones}
        bind:value={() => draft.look.cloth, (cloth) => draft.set({ cloth })}
      />
      <Slider
        label="Statur"
        {...lookRanges.width}
        words={widths}
        bind:value={() => draft.look.width, (width) => draft.set({ width })}
      />
      <Chips
        label="Extra"
        options={extras}
        bind:chosen={() => draft.look.extra, (extra) => draft.set({ extra: extra as Extra })}
      />
    </div>
    <footer>
      <!-- the status is there before its text, or it stays silent -->
      <div class={['elsewhere', { unseen: !draft.changedElsewhere }]}>
        <p role="status">{draft.changedElsewhere ? 'Auf einem anderen Gerät geändert.' : ''}</p>
        {#if draft.changedElsewhere}
          <Button
            busy={draft.busy}
            onclick={() => {
              draft.take();
              toSave();
            }}
          >
            Übernehmen
          </Button>
        {/if}
      </div>
      {#if draft.failed}
        <Note id="figure-failed" problem="Nicht gespeichert. Versuch es noch einmal." />
      {/if}
      <div class="actions">
        <Button id={saveId} tone="strong" busy={draft.busy} onclick={() => draft.save()}>
          Speichern
        </Button>
        <Button
          tone="plain"
          busy={draft.busy}
          disabled={draft.isStandard}
          onclick={() => {
            void draft.reset();
            toSave();
          }}
        >
          Zurück zur Vorgabe
        </Button>
        <span role="status">{draft.saved ? 'Gespeichert.' : ''}</span>
      </div>
    </footer>
  {/key}
{:else if live.fresh}
  <Nothing text="Diese Person ist nicht mehr da." />
{:else}
  <Loading />
{/if}

<style>
  .who {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    gap: 0 var(--space-8);
    overflow-wrap: anywhere;
  }

  .who strong {
    font-weight: 500;
  }

  .who span {
    color: var(--mid);
    font-size: var(--text-12);
  }

  .fields {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-12);
    padding: var(--space-12) 0;
  }

  /* stays in reach while the fields scroll */
  footer {
    display: grid;
    position: sticky;
    bottom: calc(var(--space-20) * -1);
    gap: var(--space-12);
    margin-bottom: calc(var(--space-20) * -1);
    padding: var(--space-16) 0 var(--space-20);
    border-top: 1px solid var(--line);
    background: var(--void);
  }

  .elsewhere,
  .actions {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-8);
  }

  .elsewhere {
    justify-content: space-between;
    color: var(--near);
    font-size: var(--text-13);
  }

  .actions > span {
    margin-left: auto;
    color: var(--mid);
    font-size: var(--text-12);
  }
</style>
