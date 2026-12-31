<script lang="ts">
  import { appear } from '../../src/motion/appear';
  import { shift } from '../../src/motion/shift';

  let { names }: { names: string[] } = $props();
</script>

<ul>
  {#each names as name (name)}
    <li data-name={name} animate:shift transition:appear>{name}</li>
  {/each}
</ul>

<style>
  ul {
    position: relative;
    width: 340px;
    padding: 0;
    list-style: none;
  }

  li {
    height: 60px;
  }
</style>
