<script lang="ts">
  import type { Snippet } from 'svelte';
  import GroupTitle from './GroupTitle.svelte';

  let { title, children }: { title: string; children: Snippet<[string]> } = $props();

  const id = $props.id();
</script>

<section aria-labelledby={id}>
  <GroupTitle {id} {title} />
  {@render children(title)}
</section>

<style>
  section {
    margin-top: var(--space-24);
  }

  section:first-child {
    margin-top: var(--space-4);
  }

  section > :global(h3) {
    margin-bottom: var(--space-8);
  }
</style>
