<script lang="ts">
  import { appear } from '../../src/motion/appear';

  let { open, names }: { open: boolean; names: string[] } = $props();
</script>

<main>
  <p>Fragen</p>
  {#if open}
    <div class="block" transition:appear>Darf ich den Ordner löschen?</div>
    <div class="block" transition:appear>Welche Spalte ist gemeint?</div>
  {/if}
  {#each names as name (name)}
    <div class="block" transition:appear>{name}</div>
  {/each}
  <p class="after">Timo Krug</p>
</main>

<style>
  .block {
    height: 80px;
    margin: 10px 0;
  }
</style>
