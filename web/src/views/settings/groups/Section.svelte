<script lang="ts">
  import type { Snippet } from 'svelte';
  import GroupTitle from '../../../parts/GroupTitle.svelte';

  let { title, children }: { title: string; children: Snippet } = $props();

  const id = $props.id();
</script>

<section aria-labelledby={id}>
  <GroupTitle {id} {title} />
  {@render children()}
</section>

<style>
  section {
    display: grid;
    grid-template-columns: minmax(0, 1fr);
    gap: var(--space-16);
    padding: var(--space-24) 0;
    border-top: 1px solid var(--line);
  }

  /* the first heading starts where it does in every view */
  section:first-of-type {
    padding-top: var(--space-4);
    border-top: 0;
  }
</style>
