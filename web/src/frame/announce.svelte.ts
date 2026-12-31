const repeatAfter = 5000;
const heard = new Map<string, number>();

export const spoken = $state({ text: '' });

export function announce(text: string): void {
  const now = performance.now();
  if (now - (heard.get(text) ?? -Infinity) < repeatAfter) return;
  heard.set(text, now);
  // a live region reads only what changes
  spoken.text = spoken.text === text ? `${text}\u00a0` : text;
}
