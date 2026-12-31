<script lang="ts">
  import type { ApprovalView } from '../../../api/types.gen';
  import { clock } from '../../../parts/clock';
  import { when } from '../../../parts/when';
  import When from '../../../parts/When.svelte';

  let { state, at }: { state: ApprovalView['state']; at: string | null } = $props();

  // "um 14:24", "gestern 14:24", "am 28.12."
  const lead = $derived.by(() => {
    if (!at) return '';
    const shown = when(new Date(at), clock.now);
    if (/^\d\d:/.test(shown)) return 'um ';
    return /^\d/.test(shown) ? 'am ' : '';
  });
</script>

<p role="status">
  {#if state === 'refused'}
    Abgelehnt
  {:else if state === 'lapsed'}
    Nicht mehr nötig, die Arbeit ist beendet.
  {:else}
    Erlaubt {lead}{#if at}<When {at} />{/if}
  {/if}
</p>
