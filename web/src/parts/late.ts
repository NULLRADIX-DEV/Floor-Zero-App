import { getContext, onDestroy, setContext } from 'svelte';
import { SvelteMap } from 'svelte/reactivity';
import { announce } from '../frame/announce.svelte';
import { layout, type Part } from '../frame/layout.svelte';
import { failed } from './failures';

export interface Lost {
  // the same thing done later clears it
  key: string;
  what: string;
  reason?: (error: unknown) => string;
}

// thrown when the host answered with problems, which a view still there shows itself
export class Refused {
  constructor(readonly text: string) {}
}

const place = Symbol('part');
const again = failed('Versuch es noch einmal.');
// a fresh state does not wipe these: a lost connection is often why they happened
const untold = new SvelteMap<string, string>();

export const late = {
  get newest(): { key: string; text: string } | undefined {
    const last = [...untold].at(-1);
    return last && { key: last[0], text: last[1] };
  },
  close: (key: string) => void untold.delete(key),
};

export const succeeded = (key: string) => void untold.delete(key);

export function tellLate({ key, what, reason = again }: Lost, error: unknown): void {
  const text = `${what}: ${error instanceof Refused ? error.text : reason(error)}`;
  // the newest stands last
  untold.delete(key);
  untold.set(key, text);
  announce(text);
}

// call in the part of the frame which its views belong to
export const standsIn = (part: Part) => setContext(place, part);

// call while a component starts: false once nobody sees it
export function whileShown(): () => boolean {
  const part = getContext<Part | undefined>(place);
  let alive = true;
  onDestroy(() => (alive = false));
  return () => alive && (!part || layout.shows(part));
}
