<script lang="ts">
  import { appear } from '../../src/motion/appear';

  let { open, direction }: { open: boolean; direction: 'row' | 'column' } = $props();
</script>

<main style:flex-direction={direction}>
  <p>Kai Nowak</p>
  {#if open}
    <div class="block" transition:appear>Mira Stein</div>
  {/if}
  <p class="after">Timo Krug</p>
</main>

<style>
  main {
    display: flex;
  }

  p,
  .block {
    width: 100px;
    height: 100px;
  }
</style>
