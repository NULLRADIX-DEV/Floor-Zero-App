<script lang="ts">
  import { clock } from './clock';
  import { fullTime, when } from './when';

  let { at }: { at: string } = $props();

  const date = $derived(new Date(at));
</script>

<time datetime={at} title={fullTime(date)}>{when(date, clock.now)}</time>

<style>
  time {
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
  }
</style>
