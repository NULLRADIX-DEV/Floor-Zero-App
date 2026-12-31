<script lang="ts">
  import type { Snippet } from 'svelte';
  import type { FieldProblem } from '../../../api/types.gen';
  import Say from '../../../parts/Say.svelte';

  interface Props {
    failed: string | null;
    saved?: boolean;
    // problems no field of the group shows
    rest?: readonly FieldProblem[];
    children?: Snippet;
  }

  let { failed, saved = false, rest = [], children }: Props = $props();

  const problem = $derived(failed ?? (rest.map(({ text }) => text).join(' ') || undefined));
</script>

{#if children}
  <div class="line">
    {@render children()}
    {#if saved}<span class="caption" role="status">Gespeichert</span>{/if}
  </div>
{/if}
{#if problem}<Say kind="trouble" text={problem} />{/if}

<style>
  .line {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-12);
  }
</style>
