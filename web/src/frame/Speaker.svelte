<script lang="ts">
  import { spoken } from './announce.svelte';
  import { announceNews } from './news.svelte';

  announceNews();
</script>

<p class="unseen" role="status">{spoken.text}</p>
