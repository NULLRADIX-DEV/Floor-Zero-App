<script lang="ts">
  import Button from '../../../parts/Button.svelte';
  import type { Saving } from '../group.svelte';
  import SaveLine from './SaveLine.svelte';

  interface Props {
    group: Saving;
    // the problems that already stand at a field
    fields: readonly string[];
    // the first start stores with its own button, but says the same failures
    inSetup?: boolean;
  }

  let { group, fields, inSetup = false }: Props = $props();

  const rest = $derived(group.problems.filter((problem) => !fields.includes(problem.field)));
</script>

{#if inSetup}
  <SaveLine failed={group.failed} {rest} />
{:else}
  <SaveLine failed={group.failed} saved={group.saved && !group.dirty} {rest}>
    <Button busy={group.busy} disabled={!group.dirty} onclick={() => group.save()}>
      Speichern
    </Button>
  </SaveLine>
{/if}
