<script lang="ts">
  let { title, id }: { title: string; id?: string } = $props();
</script>

<h3 {id}>{title}</h3>

<style>
  h3 {
    color: var(--soft);
    overflow-wrap: anywhere;
  }
</style>
