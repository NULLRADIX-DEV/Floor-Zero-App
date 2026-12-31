export type Place = DOMRect | (() => DOMRect | null);

export function rectOf(place: Place): DOMRect | null {
  const rect = typeof place === 'function' ? place() : place;
  return rect && (rect.width || rect.height) ? rect : null;
}
