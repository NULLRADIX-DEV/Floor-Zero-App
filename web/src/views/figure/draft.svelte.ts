import { untrack } from 'svelte';
import { live } from '../../api/live.svelte';
import type { FigureView } from '../../api/types.gen';
import { announce } from '../../frame/announce.svelte';
import { layout } from '../../frame/layout.svelte';
import { timing } from '../../motion/timing';
import { standardLook } from '../../office/figure/look';
import { ceoId, type FigureLook } from '../../office/state';
import { isUnanswered } from '../../parts/calls.svelte';

// a tried look, null is the standard one
type Tried = FigureLook | null;

// raw looks: the office posts them to its worker, a proxy cannot be copied
class Changing {
  id = $state(ceoId);
  // undefined: the stored look
  tried = $state.raw<Tried | undefined>(undefined);
  // sent from a sheet that has closed, shown until the answer
  leaving = $state.raw<ReadonlyMap<string, Tried>>(new Map());
}

export const changing = new Changing();

export function changeFigure(id: string): void {
  if (id !== changing.id) changing.tried = undefined;
  changing.id = id;
  layout.openPanel('figure');
}

export function withTried(
  figures: ReadonlyMap<string, FigureView>,
): ReadonlyMap<string, FigureView> {
  const { id, tried, leaving } = changing;
  const looks = new Map(leaving);
  if (tried !== undefined) looks.set(id, tried);
  if (!looks.size) return figures;
  const shown = new Map(figures);
  for (const [of, look] of looks)
    shown.set(of, { id: of, partnerId: figures.get(of)?.partnerId ?? null, look });
  return shown;
}

function leave(id: string, look: Tried | undefined): void {
  const leaving = new Map(changing.leaving);
  if (look === undefined) leaving.delete(id);
  else leaving.set(id, look);
  changing.leaving = leaving;
}

const same = (one: FigureLook, other: FigureLook) =>
  Object.entries(one).every(([part, value]) => other[part as keyof FigureLook] === value);

// drafts that outlive their sheet: a save is on its way, or it failed unseen
const kept = new Map<string, FigureDraft>();

export const draftOf = (id: string, role: string): FigureDraft =>
  kept.get(id) ?? new FigureDraft(id, role);

export class FigureDraft {
  look = $state.raw() as FigureLook;
  saved = $state(false);
  failed = $state(false);

  // the stored look the choice started from
  #base = $state.raw() as FigureLook;
  // replaced and sent looks, until the newest sent one is stored
  #own = $state.raw<readonly FigureLook[]>([]);
  #sending = $state.raw<FigureLook>();
  #shown = false;
  #frame = 0;

  constructor(
    private readonly id: string,
    private readonly role: string,
  ) {
    this.#read();
  }

  get busy(): boolean {
    return this.#sending !== undefined;
  }

  get #standard(): FigureLook {
    return standardLook(this.id, this.role);
  }

  get #stored(): FigureLook {
    return live.section('figures').get(this.id)?.look ?? this.#standard;
  }

  get isStandard(): boolean {
    return same(this.look, this.#standard) && same(this.#stored, this.#standard);
  }

  get changedElsewhere(): boolean {
    const now = this.#stored;
    return ![this.#base, this.look, ...this.#own].some((known) => same(known, now));
  }

  // an own look that has arrived ends the way of all of them
  hear(): void {
    const now = this.#stored;
    untrack(() => {
      const newest = this.#own.at(-1);
      if (!newest || !same(newest, now)) return;
      this.#base = now;
      this.#own = [];
    });
  }

  show(): void {
    this.#shown = true;
    leave(this.id, undefined);
    if (!same(this.look, this.#stored)) this.#try();
  }

  // closing brings the stored look back, one that was sent stays until the answer
  drop(): void {
    this.#shown = false;
    cancelAnimationFrame(this.#frame);
    changing.tried = undefined;
    const sent = this.#sending;
    if (!sent) return void kept.delete(this.id);
    this.look = sent;
    leave(this.id, this.#wire(sent));
  }

  take(): void {
    cancelAnimationFrame(this.#frame);
    changing.tried = undefined;
    this.#read();
  }

  set(part: Partial<FigureLook>): void {
    this.look = { ...this.look, ...part };
    this.saved = this.failed = false;
    this.#tryWhenCalm();
  }

  async reset(): Promise<void> {
    if (this.busy) return;
    this.set(this.#standard);
    await this.save();
  }

  async save(): Promise<void> {
    if (this.busy) return;
    const sent = this.look;
    const before = this.#own;
    const own = [...before, this.#stored, sent];
    this.#own = own;
    this.#sending = sent;
    this.saved = this.failed = false;
    kept.set(this.id, this);
    try {
      await live.call('figures.save', { id: this.id, look: this.#wire(sent) });
      this.#base = sent;
      this.saved = this.look === sent;
    } catch (error) {
      // without an answer it may still arrive
      if (!isUnanswered(error) && this.#own === own) this.#own = before;
      this.failed = true;
    } finally {
      this.#sending = undefined;
    }
    this.#answered();
  }

  #answered(): void {
    if (this.#shown) return void kept.delete(this.id);
    leave(this.id, undefined);
    if (!this.failed) return void kept.delete(this.id);
    const name = live.section('people').get(this.id)?.name;
    announce(
      this.id === ceoId
        ? 'Deine Figur wurde nicht gespeichert.'
        : `Die Figur von ${name} wurde nicht gespeichert.`,
    );
  }

  #wire(look: FigureLook): Tried {
    return same(look, this.#standard) ? null : look;
  }

  #read(): void {
    this.look = this.#base = this.#stored;
    this.#own = [];
    this.saved = this.failed = false;
  }

  #try(): void {
    changing.tried = this.#wire(this.look);
  }

  // many quick changes build one body
  #tryWhenCalm(): void {
    cancelAnimationFrame(this.#frame);
    const since = performance.now();
    const wait = (now: number) => {
      if (now - since < timing().quick) this.#frame = requestAnimationFrame(wait);
      else this.#try();
    };
    this.#frame = requestAnimationFrame(wait);
  }
}
