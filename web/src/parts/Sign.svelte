<script module lang="ts">
  const paths = {
    back: 'M9 3 5 7l4 4',
    check: 'm3 7.5 2.75 2.75L11 4.5',
    close: 'm3.5 3.5 7 7m0-7-7 7',
    more: 'M2.5 7h.01M7 7h.01M11.5 7h.01',
    open: 'm3 5 4 4 4-4',
    trouble: 'M7 3.75v4M7 10.25h.01M13 7A6 6 0 1 1 1 7a6 6 0 0 1 12 0Z',
  };

  export type SignName = keyof typeof paths;
</script>

<script lang="ts">
  let { name }: { name: SignName } = $props();
</script>

<svg class={name} viewBox="0 0 14 14" aria-hidden="true"><path d={paths[name]} /></svg>

<style>
  svg {
    flex: none;
    width: var(--box);
    height: var(--box);
    fill: none;
    stroke: currentColor;
    stroke-linecap: round;
    stroke-linejoin: round;
    stroke-width: 1.25;
  }

  .more {
    stroke-width: 2;
  }
</style>
