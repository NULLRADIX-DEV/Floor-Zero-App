<script lang="ts">
  import Ask from '../../src/parts/Ask.svelte';
  import Button from '../../src/parts/Button.svelte';
  import Menu from '../../src/parts/Menu.svelte';

  let { onyes }: { onyes: () => void } = $props();
  let open = $state(false);

  const ask = () => {
    open = true;
  };
</script>

<Button onclick={ask}>Anhalten</Button>
<Menu
  label="Mehr zu Summe einer Spalte"
  entries={[
    { text: 'Dringend', onclick: () => {} },
    { text: 'Beenden', onclick: ask },
  ]}
/>
<Ask
  bind:open
  title="Alles anhalten?"
  text="Alle hören sofort auf, der Stand wird gesichert."
  action="Jetzt anhalten"
  {onyes}
/>
