<script lang="ts">
  import { tick, untrack, type Snippet } from 'svelte';
  import { live } from '../../api/live.svelte';
  import { layout } from '../../frame/layout.svelte';
  import { appear } from '../../motion/appear';
  import { ridesAlong } from '../../motion/aside.svelte';
  import Button from '../../parts/Button.svelte';
  import Menu from '../../parts/Menu.svelte';
  import { ceoId } from '../state';
  import { overflow, wholeRow, type Row } from './fit';
  import { handOn, holdsFocus } from './focus';
  import { officeControls } from './officeState.svelte';
  import { freeWidth, noRoom } from './room';

  interface Props {
    onfigure?: (person: string) => void;
    listening?: Snippet<[string | null]>; // drawn always, the radio may play
    drawn?: boolean; // false: no picture, only the rooms are left
  }

  let { onfigure, listening, drawn = true }: Props = $props();

  const keys = [
    [['W', 'A', 'S', 'D'], 'laufen'],
    [['Shift'], 'rennen'],
    [['E'], 'reden'],
    [['V'], 'Ansicht'],
    [['Esc'], 'zurück'],
  ] as const;

  // somebody who has left the company has no figure to change
  const person = $derived.by(() => {
    const { place } = officeControls;
    if (place.level !== 'person') return null;
    const here = place.person === ceoId || live.section('people').has(place.person);
    return here ? place.person : null;
  });

  // in the order they stand, the lowest keep goes into the menu first
  const buttons = $derived.by(() => {
    const rooms = { id: 'rooms', text: 'Räume', keep: 3, run: () => officeControls.rooms() };
    if (!drawn) return [rooms];
    const go = (level: 'walk' | 'overview') => () => officeControls.go({ level });
    const all = [
      { id: 'walk', text: 'Laufen', keep: 5, run: go('walk') },
      { id: 'wave', text: 'Winken', keep: 1, run: () => officeControls.act('wave') },
      { id: 'dance', text: 'Tanzen', keep: 0, run: () => officeControls.act('dance') },
      { id: 'overview', text: 'Übersicht', keep: 4, run: go('overview') },
      rooms,
    ];
    if (person === null || !onfigure) return all;
    return [...all, { id: 'figure', text: 'Figur ändern', keep: 2, run: () => onfigure(person) }];
  });

  const away = $derived(noRoom());
  // what numbers and margin take of the line while the chat line is gone
  const numbers = 200;
  // chat line, gaps and margins of the foot
  const footMiddle = 656;
  const narrow = 820;

  let acts = $state<HTMLElement>();
  let bar = $state<HTMLElement>();
  let out = $state.raw<readonly string[]>([]);
  // above the line of the chat where the row does not fit into it
  let lifted = $state(false);

  const entries = $derived(
    buttons.filter(({ id }) => out.includes(id)).map(({ text, run }) => ({ text, onclick: run })),
  );

  $effect.pre(() => {
    void [buttons, out, away];
    if (!holdsFocus(bar)) return;
    const held = document.activeElement as HTMLElement;
    void tick().then(() => {
      if (!held.isConnected || !held.checkVisibility({ visibilityProperty: true })) handOn();
    });
  });

  // to the fraction, rounded widths put the last button into a second row
  const widthOf = (element: Element) => element.getBoundingClientRect().width;

  function arrange(): void {
    const style = getComputedStyle(bar!);
    const items = [...bar!.querySelectorAll<HTMLElement>(':scope > [data-act]')];
    const others = bar!.querySelectorAll<HTMLElement>(':scope > button:not([data-act])');
    const row: Row = {
      fixed: [...others].map(widthOf),
      more: widthOf(bar!.querySelector(':scope > .more')!),
      gap: parseFloat(style.columnGap),
      frame: 2 * (parseFloat(style.paddingLeft) + parseFloat(style.borderLeftWidth)) + 1,
    };
    const fitted = buttons.map(({ id, keep }) => {
      const item = items.find((item) => item.dataset.act === id);
      return { id, keep, width: item ? widthOf(item) : 0 };
    });
    const room = freeWidth();
    const beside = layout.chat ? room - numbers : Math.min(room, (layout.width - footMiddle) / 2);
    const fits = layout.width >= narrow && wholeRow(fitted, row) <= beside;
    const next = fits ? [] : overflow(fitted, row, room);
    lifted = !fits;
    if (next.join() !== out.join()) out = next;
  }

  // measured without the slide of its arrival
  function tell(): void {
    officeControls.reach = away ? 0 : window.innerHeight - acts!.offsetTop;
    layout.footSpace = away ? 0 : officeControls.reach - bar!.offsetTop;
  }

  // alone it changes with the sheet only, the whole cover also with what tell() writes
  const sheetTaken = $derived(layout.cover.left);

  $effect(() => {
    void [buttons, out, lifted, away, layout.width, layout.chat, sheetTaken];
    let frame = 0;
    const measure = () => {
      untrack(arrange);
      untrack(tell);
    };
    const sizes = new ResizeObserver(() => {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(measure);
    });
    for (const part of [acts!, bar!, ...bar!.children]) sizes.observe(part, { box: 'border-box' });
    measure();
    return () => {
      sizes.disconnect();
      cancelAnimationFrame(frame);
    };
  });
  $effect(() => () => void (layout.footSpace = officeControls.reach = 0));
</script>

<div
  bind:this={acts}
  inert={away}
  class={['acts', { lifted, away }]}
  style:--sheet-taken="{sheetTaken}px"
  style:--chat-taken="{layout.dockSpace}px"
  {@attach ridesAlong(() => layout.dockSpace)}
>
  {#if drawn && officeControls.walking}
    <div class="help" transition:appear>
      <ul class="keys">
        {#each keys as [caps, word] (word)}
          <li>
            {#each caps as cap (cap)}<kbd>{cap}</kbd>{/each}
            {word}
          </li>
        {/each}
      </ul>
      <p class="touch">Tippe auf den Boden, um dorthin zu gehen.</p>
    </div>
  {/if}
  <div bind:this={bar} class="bar" data-acts role="group" aria-label="Im Büro">
    {#each buttons as { id, text, run } (id)}
      <Button tone="plain" data-act={id} data-out={out.includes(id) || undefined} onclick={run}>
        {text}
      </Button>
    {/each}
    <span class="more" data-out={out.length === 0 || undefined}>
      <Menu label="Mehr" {entries}>Mehr</Menu>
    </span>
    {@render listening?.(person)}
  </div>
</div>

<style>
  .acts {
    display: flex;
    position: fixed;
    z-index: var(--layer-foot);
    right: calc(var(--chat-taken) + var(--margin));
    bottom: var(--space-20);
    left: calc(var(--sheet-taken) + var(--margin));
    flex-direction: column;
    align-items: flex-end;
    gap: var(--space-12);
    pointer-events: none;
  }

  .lifted {
    bottom: var(--foot);
  }

  /* sheet and chat leave no place, the strip carries the radio then */
  .away {
    visibility: hidden;
  }

  .bar {
    display: flex;
    position: relative;
    max-width: 100%;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: var(--space-4);
    padding: var(--space-4);
    border: 1px solid var(--edge);
    border-radius: calc(var(--control) / 2 + var(--space-4) + 1px);
    background: var(--glass);
    pointer-events: auto;
  }

  .bar > :global(button),
  .more > :global(button) {
    padding-inline: var(--space-12);
    white-space: nowrap;
  }

  /* the radio lines need their room also beside one button */
  .bar:has(> :global(.radio)) {
    min-width: min(360px, 100%);
    padding-inline: var(--space-12);
  }

  .more {
    display: flex;
  }

  /* out of the row and still to be measured */
  .bar > :global([data-out]) {
    position: absolute;
    visibility: hidden;
  }

  .help {
    color: var(--soft);
    font-size: var(--text-12);
    text-shadow:
      0 0 4px var(--void),
      0 0 8px var(--void);
  }

  .keys {
    display: flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: var(--space-4) var(--space-16);
    padding: 0 var(--space-12);
    list-style: none;
  }

  kbd {
    display: inline-block;
    min-width: var(--space-20);
    margin-right: var(--space-4);
    padding: 0 var(--space-4);
    border: 1px solid var(--far);
    border-radius: var(--radius-4);
    background: var(--glass);
    color: var(--near);
    font: 600 var(--text-11) / var(--space-16) var(--font-text);
    text-align: center;
    text-shadow: none;
  }

  .touch {
    display: none;
    padding: 0 var(--space-12);
    text-align: right;
  }

  @media (pointer: coarse) {
    .keys {
      display: none;
    }

    .touch {
      display: block;
    }
  }

  /* a window this narrow is a hand-held one, it needs no key list */
  @media (max-width: 819px) {
    .acts {
      align-items: center;
      bottom: calc(var(--foot) + var(--control));
    }

    .keys {
      display: none;
    }

    .bar {
      justify-content: center;
    }

    .bar > :global(button),
    .more > :global(button) {
      padding-inline: var(--space-8);
    }
  }

  @media (max-width: 479px) {
    .acts {
      right: calc(var(--chat-taken) + var(--space-16));
      left: calc(var(--sheet-taken) + var(--space-16));
    }
  }
</style>
