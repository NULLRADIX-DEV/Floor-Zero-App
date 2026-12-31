<script lang="ts">
  import { live } from '../../api/live.svelte';
  import { layout } from '../../frame/layout.svelte';
  import { appear } from '../../motion/appear';
  import Button from '../../parts/Button.svelte';
  import { handOn, holdsFocus } from './focus';
  import { officeControls } from './officeState.svelte';
  import { noRoom } from './room';

  const person = $derived(
    officeControls.walking ? live.section('people').get(officeControls.nearby ?? '') : undefined,
  );
  // no offer for the talk that is open, nor where there is no place
  const away = $derived(noRoom() || (person && layout.chat?.target?.id === person.id));

  let greeting = $state<HTMLElement>();

  $effect.pre(() => {
    if (!person && holdsFocus(greeting)) handOn();
  });
</script>

{#if person}
  <div
    bind:this={greeting}
    class={['greeting', { away }]}
    style:--reach="{officeControls.reach}px"
    style:left="{layout.cover.left}px"
    style:right="{layout.dockSpace}px"
    transition:appear
  >
    <Button
      id="greeting"
      tone="strong"
      aria-keyshortcuts="e"
      onclick={() => officeControls.talk(person.id)}
    >
      <span><kbd aria-hidden="true">E</kbd>Mit {person.name.split(' ')[0]} reden</span>
    </Button>
  </div>
{/if}

<style>
  .greeting {
    display: flex;
    position: fixed;
    z-index: var(--layer-foot);
    /* always above the bar, the radio lines make it taller */
    bottom: max(var(--foot), calc(var(--reach) + var(--space-12)));
    justify-content: center;
    padding-inline: var(--space-16);
    pointer-events: none;
  }

  .greeting > :global(button) {
    padding-left: var(--space-8);
    pointer-events: auto;
  }

  kbd {
    display: inline-block;
    min-width: var(--space-24);
    margin-right: var(--space-8);
    border-radius: var(--radius-12);
    background: var(--void);
    color: var(--near);
    font: 600 var(--text-12) / var(--space-20) var(--font-text);
    text-align: center;
  }

  .away {
    visibility: hidden;
  }

  /* a finger has no E to press */
  @media (pointer: coarse) {
    kbd {
      display: none;
    }

    .greeting > :global(button) {
      padding-left: var(--space-16);
    }
  }
</style>
