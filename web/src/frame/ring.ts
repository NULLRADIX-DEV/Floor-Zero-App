import { on } from 'svelte/events';

// a focused heading stays without ring until a key was the last thing used
export function ringOnlyByKey(): () => void {
  const first = { capture: true };
  let byPointer = true;
  const stops = [
    on(window, 'pointerdown', () => (byPointer = true), first),
    on(window, 'keydown', () => (byPointer = false), first),
    on(
      window,
      'focusin',
      ({ target }) => (target as Element).toggleAttribute('data-quiet', byPointer),
      first,
    ),
  ];
  return () => stops.forEach((stop) => stop());
}
