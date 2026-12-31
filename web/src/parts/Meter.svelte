<script lang="ts">
  let { label, value }: { label: string; value: number | null } = $props();

  const part = $derived(value === null ? 0 : Math.min(1, Math.max(0, value)));
  const percent = $derived(Math.round(part * 100));
</script>

<div class="meter">
  <div class="words" aria-hidden={value !== null}>
    <span>{label}</span>
    <span class="value">{value === null ? 'noch nichts gemessen' : `${percent} %`}</span>
  </div>
  <div
    class="track"
    {...value === null
      ? {}
      : {
          role: 'meter',
          'aria-label': label,
          'aria-valuemin': 0,
          'aria-valuemax': 100,
          'aria-valuenow': percent,
          'aria-valuetext': `${percent} %`,
        }}
  >
    <div class="bar" style:scale="{part} 1"></div>
  </div>
</div>

<style>
  .words {
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    gap: 0 var(--space-12);
    overflow-wrap: anywhere;
  }

  .value {
    color: var(--soft);
    font-variant-numeric: tabular-nums;
  }

  .track {
    height: 2px;
    margin-top: var(--space-8);
    background: var(--line);
  }

  .bar {
    height: 100%;
    background: var(--near);
    transform-origin: left;
    transition: scale var(--move) var(--ease);
  }
</style>
