let places: Map<Element, DOMRect> | undefined;

export function lift(node: HTMLElement): (() => void) | undefined {
  const before = placesOfLeaving().get(node) ?? node.getBoundingClientRect();
  const { position, width, height } = getComputedStyle(node);
  if (position === 'absolute' || position === 'fixed') return undefined;

  const { style } = node;
  const original = {
    position: style.position,
    inset: style.inset,
    width: style.width,
    height: style.height,
  };
  Object.assign(style, {
    position: 'absolute',
    inset: '0 auto auto 0',
    width,
    height,
  });
  const corner = node.getBoundingClientRect();
  style.inset = `${before.top - corner.top}px auto auto ${before.left - corner.left}px`;

  return () => Object.assign(style, original);
}

// Svelte marks all leaving nodes inert before the first one is lifted
function placesOfLeaving(): Map<Element, DOMRect> {
  if (!places) {
    const leaving = [...document.querySelectorAll('[inert]')];
    places = new Map(leaving.map((node) => [node, node.getBoundingClientRect()]));
    queueMicrotask(() => (places = undefined));
  }
  return places;
}
