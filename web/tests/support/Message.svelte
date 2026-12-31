<script lang="ts">
  import Card from '../../src/parts/Card.svelte';
  import Markdown from '../../src/parts/Markdown.svelte';

  let { tone, text }: { tone: 'mine' | 'other' | 'asks'; text: string } = $props();
</script>

<Card {tone}><Markdown {text} />{text.slice(0, 200)}</Card>
