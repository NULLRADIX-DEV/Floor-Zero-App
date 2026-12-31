<script lang="ts">
  import { layout } from '../../src/frame/layout.svelte';
</script>

<p data-testid="talk">{layout.chat?.target?.id ?? 'Alle Themen'}</p>
<div data-write><textarea aria-label="Nachricht"></textarea></div>
