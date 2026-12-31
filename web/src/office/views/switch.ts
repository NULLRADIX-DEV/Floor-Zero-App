import { pace } from '../../motion/pace';
import { glide } from '../../motion/timing';

export interface Switchable {
  readonly id: string;
  readonly ready: Promise<unknown>;
  share(part: number): void; // 0 gone, 1 alone
}

// one view after the other, turned round half way it goes on from where it is
export class ViewSwitch<View extends Switchable> {
  private readonly parts = new Map<View, number>(); // of the way, before the glide
  private readonly arrived = new Set<View>();
  private wish: View;
  private head: View;

  constructor(views: readonly View[]) {
    this.wish = this.head = views[0]!;
    for (const view of views) {
      this.parts.set(view, view === this.head ? 1 : 0);
      // a view that never gets ready is never shown
      view.ready.then(
        () => this.arrived.add(view),
        () => {},
      );
    }
    this.tell();
  }

  get wanted(): string {
    return this.wish.id;
  }

  get next(): string {
    const ids = [...this.parts.keys()].map((view) => view.id);
    return ids[(ids.indexOf(this.wish.id) + 1) % ids.length]!;
  }

  // the view that has most of the picture
  get shown(): string {
    let most = this.head;
    for (const [view, part] of this.parts) if (part > this.parts.get(most)!) most = view;
    return most.id;
  }

  // the view it is on its way to
  get heading(): { id: string; share: number } {
    return { id: this.head.id, share: glide(this.parts.get(this.head)!) };
  }

  want(id: string): void {
    this.wish = [...this.parts.keys()].find((view) => view.id === id) ?? this.wish;
  }

  // true when a share changed
  step(seconds: number, jump: boolean): boolean {
    if (this.arrived.has(this.wish)) this.head = this.wish;
    const way = jump ? 1 : seconds / pace.viewChange;
    let changed = false;
    for (const [view, part] of this.parts) {
      const toward = view === this.head ? Math.min(1, part + way) : Math.max(0, part - way);
      changed ||= toward !== part;
      this.parts.set(view, toward);
    }
    if (changed) this.tell();
    return changed;
  }

  // every view in order, a later one has the last word about what both use
  private tell(): void {
    for (const [view, part] of this.parts) view.share(glide(part));
  }
}
