<script lang="ts">
  import { onMount, tick } from 'svelte';
  import { SvelteSet } from 'svelte/reactivity';
  import { live } from '../../../api/live.svelte';
  import type { StandingView } from '../../../api/types.gen';
  import Button from '../../../parts/Button.svelte';
  import List from '../../../parts/List.svelte';
  import Row from '../../../parts/Row.svelte';
  import { failed as told, failures, notLoaded } from '../../../parts/failures';
  import Say from '../../../parts/Say.svelte';
  import When from '../../../parts/When.svelte';
  import Section from './Section.svelte';

  let items = $state.raw<readonly StandingView[] | null>(null);
  let failed = $state<string | null>(null);
  let body = $state<HTMLElement>();
  const revoking = new SvelteSet<string>();

  async function attempt(say: string, work: () => Promise<void>): Promise<void> {
    failed = null;
    try {
      await work();
    } catch (error) {
      failed = say === notLoaded ? notLoaded : told(say)(error);
    }
  }

  async function revoke(id: string): Promise<void> {
    if (revoking.has(id)) return;
    revoking.add(id);
    await attempt(failures.remove, async () => {
      await live.call('approvals.revoke', { id });
      const at = items!.findIndex((item) => item.id === id);
      const row = body!.querySelectorAll('li:not([inert])')[at];
      // only a focus that goes away with the row is moved
      const held =
        document.activeElement === document.body || row?.contains(document.activeElement);
      items = items!.filter((item) => item.id !== id);
      if (held) await focusNear(at);
    });
    revoking.delete(id);
  }

  // the row that had the focus is gone
  async function focusNear(at: number): Promise<void> {
    await tick();
    const left = body!.querySelectorAll<HTMLElement>('li:not([inert]) button');
    (left[Math.min(at, left.length - 1)] ?? body)!.focus();
  }

  onMount(() =>
    attempt(notLoaded, async () => {
      items = (await live.call('approvals.standing', {})).items;
    }),
  );
</script>

<Section title="Dauerhafte Erlaubnisse">
  <div bind:this={body} tabindex="-1">
    {#if items && !items.length}
      <p class="soft">Du hast nichts dauerhaft erlaubt.</p>
    {:else if items}
      <List {items} key={(item) => item.id} label="Dauerhafte Erlaubnisse">
        {#snippet row({ id, name, since })}
          <Row label={name} columns="minmax(0, 1fr) auto auto">
            <code>{name}</code>
            <span class="soft">seit <When at={since} /></span>
            <Button
              tone="plain"
              aria-label="{name} entziehen"
              busy={revoking.has(id)}
              onclick={() => revoke(id)}
            >
              Entziehen
            </Button>
          </Row>
        {/snippet}
      </List>
    {/if}
  </div>
  {#if failed}<Say kind="trouble" text={failed} />{/if}
</Section>

<style>
  .soft {
    color: var(--soft);
  }
</style>
