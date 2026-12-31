<script lang="ts">
  import type { Live } from '../../src/api/live.svelte';

  let { live }: { live: Live } = $props();
  const orders = $derived([...live.section('orders').values()]);
</script>

<p data-testid="derived">{orders.length}</p>
<p data-testid="size">{live.section('orders').size}</p>
<p data-testid="one">{live.section('host').get('host')?.phase ?? 'none'}</p>
<p data-testid="loaded">{live.isLoaded('questions') ? 'loaded' : 'unread'}</p>
<ul>
  {#each live.section('orders').values() as order (order.id)}
    <li>{order.title}</li>
  {/each}
</ul>
