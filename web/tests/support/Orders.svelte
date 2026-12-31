<script lang="ts">
  import Check from '../../src/parts/Check.svelte';
  import List from '../../src/parts/List.svelte';
  import Menu from '../../src/parts/Menu.svelte';
  import Row from '../../src/parts/Row.svelte';

  interface Props {
    entries: number[];
    onpick?: () => void;
    onentry?: () => void;
  }

  let { entries, onpick = () => {}, onentry = () => {} }: Props = $props();

  let done = $state<number[]>([]);
  const open = $derived(entries.map((count, id) => ({ id, count })));
  const orders = $derived(
    open.toSorted((one, other) => +done.includes(one.id) - +done.includes(other.id)),
  );
</script>

<List items={orders} key={({ id }) => id} label="To-dos">
  {#snippet row({ id, count })}
    <Row columns="auto minmax(0, 1fr) auto" label="Auftrag {id}" onclick={onpick}>
      <Check
        label="Auftrag {id} abhaken"
        hideLabel
        bind:checked={() => done.includes(id), () => (done = [...done, id])}
      />
      <span>Auftrag {id}</span>
      <Menu
        label="Mehr zu {id}"
        entries={Array.from({ length: count }, (_, index) => ({
          text: `Eintrag ${index}`,
          disabled: index === 1,
          onclick: onentry,
        }))}
      />
    </Row>
  {/snippet}
</List>
