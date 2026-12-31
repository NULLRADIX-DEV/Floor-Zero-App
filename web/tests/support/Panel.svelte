<script lang="ts">
  import { appear } from '../../src/motion/appear';

  let { open }: { open: boolean } = $props();
</script>

{#if open}
  <div class="panel" transition:appear>Kai Nowak</div>
{/if}

<style>
  .panel {
    position: fixed;
    top: 200px;
    left: 100px;
  }
</style>
