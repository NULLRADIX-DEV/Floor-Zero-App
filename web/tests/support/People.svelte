<script lang="ts">
  import List from '../../src/parts/List.svelte';
  import Row from '../../src/parts/Row.svelte';

  let { names, onpick }: { names: string[]; onpick?: (name: string) => void } = $props();
</script>

<List items={names} key={(name) => name} label="Leute">
  {#snippet row(name)}
    <Row columns="52px 140px minmax(0, 1fr)" stacks onclick={onpick && (() => onpick(name))}>
      <span>14:24</span>
      <button class="name">{name}</button>
      <span>Ändert summe.cs</span>
      {#snippet folded()}<p>Alles über {name}</p>{/snippet}
    </Row>
  {/snippet}
</List>
