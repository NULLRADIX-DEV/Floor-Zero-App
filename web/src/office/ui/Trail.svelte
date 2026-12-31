<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { layout } from '../../frame/layout.svelte';
  import { appear } from '../../motion/appear';
  import { roomOf } from '../floor/rooms';
  import type { RoomId } from '../floor/shapes';
  import { deskPlace } from '../labels/deskPlace';
  import { ceoId } from '../state';
  import type { Place } from '../office';
  import { handOn, holdsFocus } from './focus';
  import { officeControls } from './officeState.svelte';

  interface Step {
    text: string;
    place: Place;
  }

  const roomStep = (room: RoomId): Step => ({
    text: roomOf(room).title,
    place: { level: 'room', room },
  });

  function below(place: Place): Step[] {
    if (place.level === 'walk') return [{ text: 'Laufen', place }];
    if (place.level === 'room') return [roomStep(place.room as RoomId)];
    if (place.level !== 'person') return [];
    if (place.person === ceoId) return [roomStep('ceo'), { text: 'Du', place }];
    const person = live.section('people').get(place.person);
    if (!person) return [];
    return [roomStep(deskPlace(person.role, person.team).room), { text: person.name, place }];
  }

  const steps = $derived.by((): Step[] => {
    const { place, view } = officeControls;
    if (place.level === 'overview') return [];
    const floor: Step[] = view === 'dots' ? [{ text: 'Etage', place: { level: 'floor' } }] : [];
    return [{ text: 'Übersicht', place: { level: 'overview' } }, ...floor, ...below(place)];
  });

  let bar = $state<HTMLElement>();
  // with less free width a strip reaches over the steps
  const underStrips = $derived(layout.width - layout.dockSpace < 1180);

  // a step that goes away takes the focus with it
  $effect.pre(() => {
    const levels: string[] = steps.map(({ place }) => place.level);
    const held = document.activeElement as HTMLElement | null;
    if (holdsFocus(bar) && !levels.includes(held?.dataset.level ?? '')) handOn();
  });

  // measured without the slide of its arrival
  $effect(() => {
    void [layout.width, layout.stripSpace, layout.chat];
    layout.headSpace = steps.length && bar ? bar.offsetTop + bar.offsetHeight : 0;
  });
  $effect(() => () => void (layout.headSpace = 0));
</script>

{#if steps.length}
  <nav
    bind:this={bar}
    class={{ underStrips }}
    aria-label="Zoomstufe"
    inert={layout.covers}
    style:--strips="{layout.stripSpace}px"
    style:--dock="{layout.dockSpace}px"
    transition:appear
  >
    <ol>
      {#each steps as step, index (step.place.level)}
        <li>
          <button
            type="button"
            data-level={step.place.level}
            aria-current={index === steps.length - 1 ? 'page' : undefined}
            onclick={() => officeControls.go(step.place)}
          >
            {step.text}
          </button>
        </li>
      {/each}
    </ol>
  </nav>
{/if}

<style>
  nav {
    position: fixed;
    z-index: var(--layer-head);
    top: var(--head);
    left: var(--margin);
    max-width: calc(100% - var(--dock) - var(--margin) * 2);
  }

  ol {
    display: flex;
    flex-wrap: wrap;
    padding: 0;
    list-style: none;
  }

  li + li::before {
    padding: 0 var(--space-8);
    color: var(--far);
    content: '/';
  }

  li {
    display: flex;
    align-items: center;
    font-size: var(--text-13);
  }

  button {
    min-height: var(--control);
    color: var(--soft);
    text-shadow:
      0 0 4px var(--void),
      0 0 8px var(--void);
    transition: color var(--move-quick) var(--ease);
  }

  button:hover,
  button[aria-current] {
    color: var(--near);
  }

  .underStrips {
    top: calc(var(--head) + var(--strips));
  }

  @media (max-width: 479px) {
    nav {
      left: var(--space-16);
    }
  }
</style>
