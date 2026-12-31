<script lang="ts">
  import { rooms } from '../floor/rooms';
  import { roomKey, type Labels } from './labels.svelte.js';
  import { spokenName, waiting } from './words';

  let { labels, dots }: { labels: Labels; dots: boolean } = $props();

  const steps: Record<string, 1 | -1> = {
    ArrowRight: 1,
    ArrowDown: 1,
    ArrowLeft: -1,
    ArrowUp: -1,
  };

  function arrows(event: KeyboardEvent, id: string): void {
    const by = steps[event.key];
    if (!by || event.altKey || event.ctrlKey || event.metaKey) return;
    event.preventDefault();
    event.stopPropagation();
    labels.walk(id, by);
  }
</script>

<div class={['labels', { dots }]}>
  {#each rooms as room (room.id)}
    {const key = $derived(roomKey(room.id))}
    <button
      type="button"
      class="room"
      {@attach labels.tag(key)}
      onfocus={() => labels.focus(key)}
      onblur={() => labels.focus(null)}
      onclick={() => labels.picks.room(room.id)}
    >
      {room.title}
    </button>
  {/each}
  {#each labels.people as person (person.id)}
    {const speech = $derived(labels.speech.get(person.id))}
    <button
      type="button"
      class="who"
      id="person-{person.id}"
      aria-label={spokenName(person)}
      aria-describedby={speech ? `speech-${person.id}` : undefined}
      {@attach labels.tag(person.id)}
      onfocus={() => labels.focus(person.id)}
      onblur={() => labels.focus(null)}
      onpointerenter={() => labels.point(person.id)}
      onpointerleave={() => labels.point(null)}
      onkeydown={(event) => arrows(event, person.id)}
      onclick={() => labels.picks.person(person.id)}
    >
      {#if speech}
        <span class="speech" id="speech-{person.id}" {@attach labels.bubbleOf(person.id)}>
          {speech}
        </span>
      {/if}
      <span class="card">
        <span class={['name', { hand: person.hand }]}>{person.name}</span>
        <span class="doing">{person.doing}</span>
        {#if person.hand}
          <span class="ask">{waiting}</span>
        {/if}
      </span>
    </button>
  {/each}
</div>

<style>
  .labels {
    position: absolute;
    z-index: var(--layer-shade);
    inset: 0;
    overflow: clip;
    pointer-events: none;
  }

  button {
    position: absolute;
    top: 0;
    left: 0;
    width: max-content;
    opacity: 0;
    white-space: nowrap;
    transition: opacity var(--move-quick) var(--ease);
  }

  button:global(.shown) {
    opacity: 1;
    pointer-events: auto;
  }

  .name,
  .ask,
  .doing {
    text-shadow:
      0 0 4px var(--void),
      0 0 7px var(--void),
      0 1px 2px var(--void);
  }

  .room {
    text-shadow:
      0 0 5px var(--void),
      0 0 9px var(--void),
      0 1px 2px var(--void);
    color: var(--soft);
    font: 600 var(--text-11) / 16px var(--font-room);
    letter-spacing: 0.2em;
    text-transform: uppercase;
  }

  .room:hover {
    color: var(--near);
  }

  .who {
    display: flex;
    flex-direction: column;
    align-items: center;
    max-width: 250px;
    font-size: var(--text-11);
    line-height: 15px;
    text-align: center;
  }

  .who::after {
    position: absolute;
    top: 100%;
    left: calc(50% - var(--slide, 0px));
    width: 1px;
    height: var(--lift, 0px);
    background: var(--edge);
    content: '';
  }

  .card {
    display: flex;
    flex-direction: column;
    align-items: center;
    max-width: 100%;
  }

  .name,
  .ask,
  .doing {
    max-width: 100%;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  .name {
    color: var(--soft);
    font-weight: 500;
  }

  .who:hover .name,
  .who:global(.full) .name,
  .who:global(.near) .name {
    color: var(--near);
  }

  .who:global(.near) .name {
    font-size: var(--text-12);
  }

  .hand::before {
    display: inline-block;
    width: 7px;
    height: 7px;
    margin-right: 5px;
    border-radius: 50%;
    background: var(--near);
    content: '';
  }

  .name.hand {
    color: var(--near);
  }

  .ask,
  .doing {
    display: none;
  }

  .doing {
    color: var(--soft);
  }

  .who:is(:global(.full), :global(.slim)) .card {
    border: 1px solid var(--edge);
    border-radius: var(--radius-6);
    background: var(--glass);
  }

  .who:global(.full) .card {
    padding: 5px var(--space-12) 6px;
  }

  .who:global(.slim) .card {
    padding: 2px var(--space-8);
  }

  .who:is(:global(.full), :global(.slim)) .name {
    font-size: var(--text-13);
    line-height: 18px;
  }

  .who:is(:global(.full), :global(.slim)) :is(.name, .ask),
  .who:is(:global(.full), :global(.slim)) .doing {
    display: block;
    text-shadow: none;
  }

  /* the work tells the wait already */
  .who:is(:global(.full), :global(.told)) .doing:not(:empty) ~ .ask {
    display: none;
  }

  /* kept out of the box but measured, until there is room for it */
  .who:global(.slim) .doing {
    position: absolute;
    visibility: hidden;
    width: max-content;
    max-width: 190px;
    opacity: 0;
  }

  .who:global(.slim.told) .doing {
    position: static;
    visibility: visible;
    max-width: min(190px, 100%);
    opacity: 1;
    transition: opacity var(--move-quick) var(--ease);
  }

  .dots .who:is(:global(.full), :global(.slim)) .card {
    /* as much room for the words as without the glass */
    max-width: calc(190px + 2 * var(--space-8));
    padding: 2px var(--space-8);
    border: 0;
  }

  .dots .who:is(:global(.full), :global(.slim)) .name {
    font-size: var(--text-12);
    line-height: 16px;
  }

  .dots .who:is(:global(.full), :global(.slim)) :is(.name, .ask, .doing) {
    text-shadow:
      0 0 4px var(--void),
      0 0 4px var(--void),
      0 0 8px var(--void);
  }

  .speech {
    position: absolute;
    bottom: calc(100% + 10px + var(--raise, 0px));
    left: calc(50% + var(--shift, 0px));
    translate: -50% 0;
    width: max-content;
    max-width: 230px;
    padding: 7px 13px;
    border-radius: var(--radius-12);
    background: var(--near);
    color: var(--void);
    font-size: var(--text-13);
    line-height: 18px;
    text-align: left;
    white-space: normal;
    overflow-wrap: anywhere;
    /* the names it covers fade first */
    transition: opacity var(--move-quick) var(--ease) calc(var(--move-quick) / 2);

    @starting-style {
      opacity: 0;
    }
  }

  /* kept out of the picture but measured, until there is room for it */
  .who:global(.mute) .speech {
    visibility: hidden;
    opacity: 0;
  }

  .speech::after {
    position: absolute;
    bottom: -6px;
    left: 50%;
    margin-left: -6px;
    border: 6px solid transparent;
    border-top-color: var(--near);
    border-bottom: 0;
    content: '';
  }
</style>
