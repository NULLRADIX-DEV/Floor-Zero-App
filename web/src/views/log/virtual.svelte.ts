import { tick } from 'svelte';
import { on } from 'svelte/events';

const spare = 8;

const scrolls = (node: Element) => /auto|scroll/.test(getComputedStyle(node).overflowY);

function scrollerOf(node: Element): Element {
  let at = node.parentElement;
  while (at && !scrolls(at)) at = at.parentElement;
  return at ?? document.documentElement;
}

interface Rows {
  keys: () => readonly number[];
  isOpen: (key: number) => boolean;
}

// Only the rows in sight are in the page, closed ones are all equally high
export class VirtualRows {
  // how far the scroll area has gone into the list, and how much it shows
  seen = $state.raw({ top: 0, height: 900 });
  rowHeight = $state(38);
  #heights = $state.raw(new Map<number, number>());
  #list: HTMLElement | undefined;
  #scroller: Element | undefined;
  #rows: Rows;

  constructor(rows: Rows) {
    this.#rows = rows;
  }

  offsets = $derived.by(() => {
    const offsets = [0];
    for (const key of this.#rows.keys()) {
      const open = this.#rows.isOpen(key);
      offsets.push(offsets.at(-1)! + ((open && this.#heights.get(key)) || this.rowHeight));
    }
    return offsets;
  });

  get total(): number {
    return this.offsets.at(-1)!;
  }

  range = $derived.by(() => {
    const { top, height } = this.seen;
    const count = this.offsets.length - 1;
    const room = spare * this.rowHeight;
    let start = 0;
    while (start < count && this.offsets[start + 1]! < top - room) start++;
    let end = start;
    while (end < count && this.offsets[end]! < top + height + room) end++;
    return { start, end, above: this.offsets[start]!, below: this.total - this.offsets[end]! };
  });

  watch = (list: HTMLElement) => {
    this.#list = list;
    this.#scroller = scrollerOf(list);
    // one frame later, or what the change draws is measured in the same round
    const resized = new ResizeObserver(() => requestAnimationFrame(() => this.look()));
    resized.observe(this.#scroller);
    resized.observe(list);
    const stop = on(this.#scroller, 'scroll', () => this.look());
    return () => {
      stop();
      resized.disconnect();
    };
  };

  measure = (key: number) => (row: HTMLElement) => {
    const resized = new ResizeObserver(([entry]) => {
      const height = entry!.borderBoxSize[0]!.blockSize;
      if (height) requestAnimationFrame(() => this.#keep(key, height));
    });
    resized.observe(row);
    return () => resized.disconnect();
  };

  #keep(key: number, height: number): void {
    if (!this.#rows.isOpen(key)) this.rowHeight = height;
    else if (this.#heights.get(key) !== height)
      this.#heights = new Map(this.#heights).set(key, height);
  }

  look(): void {
    if (!this.#list || !this.#scroller) return;
    const top = this.#scroller.getBoundingClientRect().top - this.#list.getBoundingClientRect().top;
    const height = this.#scroller.clientHeight;
    if (top !== this.seen.top || height !== this.seen.height) this.seen = { top, height };
  }

  get atTop(): boolean {
    return this.seen.top < this.rowHeight / 2;
  }

  toTop(): void {
    if (this.#scroller) this.#scroller.scrollTop = 0;
    this.look();
  }

  // call before the rows change: the first row in sight stays where it is
  hold(before: readonly number[], offsets: readonly number[]): void {
    const { top } = this.seen;
    const first = offsets.findIndex((_, index) => offsets[index + 1]! > top);
    const key = before[first];
    if (key === undefined) return;
    void tick().then(() => {
      const at = this.#rows.keys().indexOf(key);
      if (at < 0 || !this.#scroller) return;
      this.#scroller.scrollTop += this.offsets[at]! - offsets[first]!;
      this.look();
    });
  }
}
