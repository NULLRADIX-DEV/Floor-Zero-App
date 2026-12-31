import { clickSlack } from '../camera/input';

// a drag or a wheel that starts on a name belongs to the camera, a click stays on the name
export function passThrough(names: HTMLElement, canvas: HTMLElement): () => void {
  const listening = new AbortController();
  const { signal } = listening;
  const held = new Set<number>(); // pointers the canvas has
  let press: PointerEvent | null = null;

  const give = (event: PointerEvent) => canvas.dispatchEvent(new PointerEvent(event.type, event));
  const forget = (event: PointerEvent) => {
    held.delete(event.pointerId);
    if (press?.pointerId === event.pointerId) press = null;
  };

  canvas.addEventListener('pointerdown', (event) => held.add(event.pointerId), { signal });
  window.addEventListener('pointerup', forget, { signal, capture: true });
  window.addEventListener('pointercancel', forget, { signal, capture: true });
  names.addEventListener(
    'pointerdown',
    (event) => {
      // the second finger of a pinch goes at once, and takes a waiting first one with it
      if (!held.size && (!press || press.pointerId === event.pointerId)) press = event;
      else {
        if (press) give(press);
        press = null;
        give(event);
      }
    },
    { signal },
  );
  window.addEventListener(
    'pointermove',
    (event) => {
      if (press?.pointerId !== event.pointerId) return;
      const away = Math.hypot(event.clientX - press.clientX, event.clientY - press.clientY);
      if (away < clickSlack) return;
      const start = press;
      press = null;
      (document.activeElement as HTMLElement | null)?.blur();
      give(start);
      give(event);
    },
    { signal },
  );
  names.addEventListener(
    'wheel',
    (event) => {
      event.preventDefault();
      canvas.dispatchEvent(new WheelEvent('wheel', event));
    },
    { signal, passive: false },
  );
  names.addEventListener('contextmenu', (event) => event.preventDefault(), { signal });

  return () => listening.abort();
}
