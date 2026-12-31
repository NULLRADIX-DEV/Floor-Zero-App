import { SvelteMap } from 'svelte/reactivity';
import { action, dropKept, keptFor } from '../../parts/calls.svelte';
import { failed } from '../../parts/failures';
import type { Lost } from '../../parts/late';

const unsaved = (error: unknown) =>
  `Anmerkung nicht gespeichert. ${failed('Versuch es noch einmal.')(error)}`;

// What was typed at the paragraphs of one plan and how saving it went
export class Drafts {
  writing = $state<number | null>(null);
  readonly texts = $state<Record<number, string>>({});
  readonly saving = new SvelteMap<number, ReturnType<typeof action>>();
  readonly #viewers = new Set<() => boolean>();
  readonly #key: string;

  constructor(key: string) {
    this.#key = key;
  }

  get halfWritten(): number | undefined {
    const found = Object.entries(this.texts).find(([, text]) => text.trim());
    return found && Number(found[0]);
  }

  // a view shows them until what is returned here is called
  join(shown: () => boolean): () => void {
    this.#viewers.add(shown);
    return () => {
      this.#viewers.delete(shown);
      if (this.#viewers.size) return;
      this.writing = null;
      const isSaving = [...this.saving.values()].some((call) => call.busy);
      if (this.halfWritten === undefined && !isSaving) dropKept(this.#key);
    };
  }

  // for a plan that no longer waits, what is on its way stays
  discard(): void {
    for (const number of Object.keys(this.texts).map(Number)) {
      if (this.saving.get(number)?.busy) continue;
      delete this.texts[number];
      this.saving.get(number)?.clear();
    }
    this.writing = null;
  }

  open(number: number): void {
    const isShown = () => [...this.#viewers].some((shown) => shown());
    if (!this.saving.has(number)) this.saving.set(number, action(undefined, isShown));
    this.writing = number;
  }

  // true if it arrived and nothing else was typed meanwhile
  async save(
    number: number,
    about: Lost,
    send: (text: string) => Promise<unknown>,
  ): Promise<boolean> {
    const text = this.texts[number]?.trim();
    if (!text) return false;
    const arrived = await this.saving.get(number)!.run(() => send(text), unsaved, about);
    return arrived && this.texts[number]?.trim() === text;
  }
}

export function draftsOf(planId: string, version: number): Drafts {
  const key = `draft:${planId}:${version}`;
  return keptFor(key, () => new Drafts(key));
}
