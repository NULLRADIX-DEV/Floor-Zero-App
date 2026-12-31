<script lang="ts">
  import { untrack } from 'svelte';
  import { live } from '../../api/live.svelte';
  import type { LogGroup } from '../../api/types.gen';
  import { appear } from '../../motion/appear';
  import { shift } from '../../motion/shift';
  import { arrows } from '../../parts/arrows';
  import Button from '../../parts/Button.svelte';
  import Chips from '../../parts/Chips.svelte';
  import { notLoaded } from '../../parts/failures';
  import Loading from '../../parts/Loading.svelte';
  import Menu from '../../parts/Menu.svelte';
  import Say from '../../parts/Say.svelte';
  import Sign from '../../parts/Sign.svelte';
  import Switch from '../../parts/Switch.svelte';
  import { allLines, LogBook } from './book.svelte';
  import LogRow from './LogRow.svelte';
  import Now from './Now.svelte';
  import { VirtualRows } from './virtual.svelte';

  const groups: { value: LogGroup | 'all'; text: string }[] = [
    { value: 'all', text: 'Alles' },
    { value: 'messages', text: 'Nachrichten' },
    { value: 'work', text: 'Arbeit' },
    { value: 'archive', text: 'Archiv' },
    { value: 'decisions', text: 'Entscheidungen' },
    { value: 'trouble', text: 'Fehler' },
  ];

  const people = $derived([...live.section('people').values()]);
  const teams = $derived([...new Set(people.map((person) => person.team))]);
  const book = new LogBook(live.call, (id) => live.section('people').get(id ?? '')?.team);
  const rows = new VirtualRows({
    keys: () => book.lines.map((line) => line.id),
    isOpen: (id) => book.open.has(id),
  });

  const shown = $derived(book.lines.slice(rows.range.start, rows.range.end));
  const person = $derived(people.find((one) => one.id === book.filter.personId));
  const empty = $derived(!book.lines.length && !book.loading && !book.failed);

  $effect(() => live.onFlow('log', (lines) => book.take(lines)));

  // a new start of the host brings a new state
  $effect(() => {
    void live.fresh;
    untrack(() => void book.reload());
  });

  let drawn: { keys: number[]; offsets: number[] } = { keys: [], offsets: [0] };
  $effect.pre(() => {
    const keys = book.lines.map((line) => line.id);
    untrack(() => {
      if (!rows.atTop) rows.hold(drawn.keys, drawn.offsets);
      drawn = { keys, offsets: rows.offsets };
    });
  });
  $effect(() => {
    const offsets = rows.offsets;
    drawn = { keys: drawn.keys, offsets };
  });

  $effect(() => {
    const atTop = rows.atTop;
    untrack(() => {
      book.atTop = atTop;
      if (atTop && book.stale) void book.reload();
      else if (atTop && !book.hasNewer) book.waiting = 0;
      if (!atTop) book.arrived.clear();
    });
  });

  // more lines before the reader reaches an end
  $effect(() => {
    const { top, height } = rows.seen;
    const room = 16 * rows.rowHeight;
    if (book.loading || book.failed || !book.lines.length) return;
    if (book.more && top + height > rows.total - room) untrack(() => void book.older());
    else if (book.hasNewer && top < room) untrack(() => void book.newer());
  });

  function leadUp(): void {
    if (book.hasNewer || book.stale) void book.reload();
    book.waiting = 0;
    rows.toTop();
  }

  // an empty answer means no movement
  const slide: typeof shift = (node, places) => (rows.atTop ? shift(node, places) : {});

  const arrive = (node: HTMLElement, id: number) => (book.arrived.has(id) ? appear(node) : {});
</script>

<div class="log">
  <Now />

  <div class="filters">
    <Chips
      label="Art"
      hideLabel
      options={groups}
      bind:chosen={
        () => book.filter.group ?? 'all',
        (value) => void book.filterBy({ group: value === 'all' ? null : (value as LogGroup) })
      }
    />
    <div class="more">
      <Menu
        label="Person wählen"
        entries={[
          { text: 'Alle Personen', onclick: () => void book.filterBy({ personId: null }) },
          ...people.map(({ id, name }) => ({
            text: name,
            onclick: () => void book.filterBy({ personId: id }),
          })),
        ]}
      >
        <span class="pick">{person?.name ?? 'Alle Personen'}<Sign name="open" /></span>
      </Menu>
      <Menu
        label="Team wählen"
        entries={[
          { text: 'Alle Teams', onclick: () => void book.filterBy({ team: null }) },
          ...teams.map((team) => ({ text: team, onclick: () => void book.filterBy({ team }) })),
        ]}
      >
        <span class="pick">{book.filter.team ?? 'Alle Teams'}<Sign name="open" /></span>
      </Menu>
      <span class="details">
        <Switch
          label="Auch Einzelheiten"
          bind:checked={() => book.filter.details, (details) => void book.filterBy({ details })}
        />
      </span>
    </div>
  </div>

  <div>
    <div class="lead">
      {#if book.waiting}
        <span transition:appear>
          <Button tone="strong" onclick={leadUp}>
            {book.waiting === 1 ? '1 neuer Eintrag' : `${book.waiting} neue Einträge`}
          </Button>
        </span>
      {/if}
    </div>

    <ul
      class={['entries', { some: book.lines.length }]}
      aria-label="Einträge"
      style:padding-top="{rows.range.above}px"
      style:padding-bottom="{rows.range.below}px"
      {@attach rows.watch}
      {@attach arrows(':scope > li')}
    >
      {#each shown as line (line.id)}
        <li animate:slide in:arrive={line.id} {@attach rows.measure(line.id)}>
          <LogRow {line} {book} />
        </li>
      {/each}
    </ul>

    {#if book.failed}
      <Loading problem={notLoaded} onretry={() => void book.retry()} />
    {:else if book.loading}
      <Loading />
    {:else if empty && book.filtered}
      <Say
        kind="empty"
        text="Dazu gibt es nichts."
        action={{
          text: 'Filter zurücksetzen',
          onclick: () => void book.filterBy({ ...allLines, details: book.filter.details }),
        }}
      />
    {:else if empty}
      <Say kind="empty" text="Noch ist nichts passiert." />
    {/if}
  </div>
</div>

<style>
  .log {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-20);
    container-type: inline-size;
    overflow-anchor: none;
  }

  .filters {
    display: grid;
    gap: var(--space-8);
  }

  .more {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    column-gap: var(--space-8);
    margin-left: calc(var(--space-16) * -1);
  }

  .pick {
    display: flex;
    align-items: center;
    gap: var(--space-4);
  }

  .details {
    margin-left: auto;
  }

  @container (max-width: 480px) {
    .details {
      margin-left: var(--space-16);
    }
  }

  .lead {
    display: flex;
    position: sticky;
    z-index: 1;
    top: var(--space-8);
    justify-content: center;
    height: var(--control);
    margin-bottom: calc(var(--control) * -1);
    pointer-events: none;
  }

  .lead > span {
    pointer-events: auto;
  }

  .entries {
    position: relative;
    padding: 0;
    list-style: none;
  }

  .some {
    border-bottom: 1px solid var(--line);
  }
</style>
