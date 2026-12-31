import { untrack } from 'svelte';
import type { Live } from '../../api/live.svelte';
import type { FigureView, MomentView } from '../../api/types.gen';
import { pace } from '../../motion/pace';
import type { Office } from '../office';
import type { OfficeState } from '../state';
import { officeMomentOf } from './moments';
import { atRest, officeStateOf } from './officeState';

export class OfficeFeed {
  #fresh = -1;
  #freshSince = 0;
  #last: OfficeState | null = null;

  constructor(
    private readonly live: Pick<Live, 'section' | 'onFlow' | 'fresh'>,
    private readonly clock: () => Date,
    private readonly figures: () => ReadonlyMap<string, FigureView> = () => live.section('figures'),
  ) {}

  connect(office: Office): () => void {
    // an effect runs once for all changes of a batch
    const stopState = $effect.root(() => {
      $effect(() => this.#update(office));
    });
    const stopMoments = this.live.onFlow('moments', (moments) => this.#tell(office, moments));
    return () => {
      stopState();
      stopMoments();
    };
  }

  #update(office: Office): void {
    if (this.live.fresh === 0) return;
    this.#noteFresh();
    const stale = this.live.section('host').get('host')?.phase === 'noDatabase';
    const halted = stale || this.live.section('alarm').get('alarm')?.open === true;
    const state = (stale && this.#last) || this.#read();
    this.#last = state;
    untrack(() => office.update(halted ? atRest(state) : state));
  }

  #read(): OfficeState {
    const sections = {
      people: this.live.section('people'),
      questions: this.live.section('questions'),
      approvals: this.live.section('approvals'),
      orders: this.live.section('orders'),
      plans: this.live.section('plans'),
      figures: this.figures(),
    };
    return officeStateOf(sections, this.clock());
  }

  #tell(office: Office, moments: readonly MomentView[]): void {
    this.#noteFresh();
    const oldest = Math.max(this.#freshSince, this.clock().getTime() - pace.messageAge * 1000);
    for (const moment of moments)
      if (Date.parse(moment.at) >= oldest) office.tell(officeMomentOf(moment));
  }

  // what happened before a fresh start is old
  #noteFresh(): void {
    if (this.live.fresh === this.#fresh) return;
    this.#fresh = this.live.fresh;
    this.#freshSince = this.clock().getTime();
  }
}
