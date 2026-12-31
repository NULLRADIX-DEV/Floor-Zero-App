<script lang="ts">
  let { texts, shown }: { texts: readonly string[]; shown: number } = $props();
</script>

<span class="swap">
  {#each texts as text, index (index)}
    <span class={{ hidden: index !== shown }}>{text}</span>
  {/each}
</span>

<style>
  .swap {
    display: inline-grid;
    justify-items: center;
  }

  .swap > span {
    grid-area: 1 / 1;
  }

  .hidden {
    visibility: hidden;
  }
</style>
