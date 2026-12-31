import { tick, untrack } from 'svelte';
import type { Cover, StageTarget } from '../stage/stage';
import type { PanelEntry } from './panels';

export interface Sizes {
  head: number;
  foot: number;
  margin: number;
  sheet: number;
  sheetWide: number;
  dock: number;
  dockWide: number;
}

export type Part = 'sheet' | 'chat';

export interface Detail {
  title: string;
  back: () => void;
}

export const narrowWidth = 820;
// what logo, menu, stop and clock need beside the chat
const headRoom = 480;
// less of the office than this is only a crumb between sheet and chat
const sliver = 200;
// the share of a narrow window a low sheet takes
const lowShare = 0.55;

function sizesFromTokens(): Sizes {
  const styles = getComputedStyle(document.documentElement);
  const size = (name: string) => parseFloat(styles.getPropertyValue(name));
  return {
    head: size('--head'),
    foot: size('--foot'),
    margin: size('--margin'),
    sheet: size('--sheet'),
    sheetWide: size('--sheet-wide'),
    dock: size('--dock'),
    dockWide: size('--dock-wide'),
  };
}

const focused = () => globalThis.document?.activeElement ?? null;

// Back to where the focus was, unless it has gone somewhere else meanwhile
async function giveBack(part: Part, to: Element | null | undefined): Promise<void> {
  const isHere = () => {
    const at = focused();
    return Boolean(at && (at === document.body || at.closest(`[data-part="${part}"]`)));
  };
  if (!isHere()) return;
  await tick();
  // what opened meanwhile may have taken it
  if (!isHere()) return;
  // the page itself was no place to come back to
  const target = (to === document.body ? null : to) as HTMLElement | null | undefined;
  // a list that was drawn anew has the same id on a new element
  const again = target?.isConnected ? target : document.getElementById(target?.id ?? '');
  const inPart = (inner: string) =>
    document.querySelector<HTMLElement>(`[data-part="${part}"]${inner}`);
  const heading = inPart(' h2[tabindex]') ?? inPart('');
  // a bar that has folded meanwhile hides the opener, its menu stands for it
  const menu = document.querySelector<HTMLElement>('header [aria-haspopup="menu"]');
  const isHidden = again && !(again as HTMLElement).checkVisibility();
  (isHidden ? menu : ((again as HTMLElement | null) ?? heading))?.focus();
}

export class Layout {
  panels = $state.raw<readonly PanelEntry[]>([]);
  sheet = $state<string | null>(null);
  chat = $state.raw<{ target: StageTarget | null } | null>(null);
  wide = $state(false);
  front = $state<Part>('sheet');
  // the chat that opens shall take the focus into its writing field
  writeAsked = $state(false);
  width = $state(0);
  height = $state(0);
  // the height of the strips, sheet and chat start below them
  stripSpace = $state(0);
  // how far the bars of the office reach in from the top and the bottom
  headSpace = $state(0);
  footSpace = $state(0);
  details = $state.raw<Partial<Record<Part, Detail>>>({});

  #openers: Partial<Record<Part, Element | null>> = {};
  #froms: Partial<Record<Part, Element | null>> = {};
  // the chat was opened from the office, one Escape closes it
  #isFromOffice = false;
  #sizes: () => Sizes;
  #known: Sizes | undefined;

  constructor(sizes = sizesFromTokens) {
    this.#sizes = sizes;
  }

  get panel(): PanelEntry | undefined {
    return this.panels.find((panel) => panel.id === this.sheet);
  }

  // false once closed, and in a narrow window while the other part lies over it
  shows(part: Part): boolean {
    const isOpen = part === 'sheet' ? this.sheet !== null : this.chat !== null;
    const both = this.sheet !== null && this.chat !== null;
    return isOpen && !(this.width < narrowWidth && both && this.front !== part);
  }

  openPanel(id: string): void {
    const panel = this.panels.find((panel) => panel.id === id);
    if (!panel) return;
    if (panel.width === 'dock') return this.openChat();
    if (this.sheet === null) this.#openers.sheet = focused();
    else if (this.sheet !== id) this.#forget('sheet');
    this.sheet = id;
    this.front = 'sheet';
  }

  // without a target the chat stays with whom it is
  openChat(target?: StageTarget | null): void {
    if (!this.chat) this.#openers.chat = focused();
    if (target !== undefined) this.#isFromOffice = false;
    this.chat = { target: target === undefined ? (this.chat?.target ?? null) : target };
    this.front = 'chat';
  }

  openTalk(target: StageTarget): void {
    this.openChat(target);
    this.#isFromOffice = true;
  }

  write(): void {
    if (!this.chat) this.openChat();
    this.front = 'chat';
    this.writeAsked = true;
  }

  closeSheet(): void {
    if (this.sheet === null) return;
    void giveBack('sheet', this.#openers.sheet);
    this.sheet = null;
    this.#forget('sheet');
    this.front = 'chat';
  }

  closeChat(): void {
    if (!this.chat) return;
    void giveBack('chat', this.#openers.chat);
    this.chat = null;
    this.writeAsked = false;
    this.#isFromOffice = false;
    this.#forget('chat');
    this.front = 'sheet';
  }

  // an open view shows a detail with a title and a way back, null: it is back by itself
  detail(part: Part, detail: Detail | null): void {
    // a view may call this from an effect, which must not depend on what is read here
    untrack(() => {
      if (!detail) {
        if (!this.details[part]) return;
        void giveBack(part, this.#froms[part]);
        return this.#forget(part);
      }
      if (!this.details[part]) this.#froms[part] = focused();
      this.details = { ...this.details, [part]: detail };
    });
  }

  stepBack(part: Part): void {
    const detail = this.details[part];
    this.detail(part, null);
    detail?.back();
  }

  // the topmost, a detail first; false: nothing was open
  close(): boolean {
    const isOpen = this.sheet !== null || this.chat !== null;
    const chatIsTop = this.chat && (this.front === 'chat' || this.sheet === null);
    const part = chatIsTop ? 'chat' : 'sheet';
    if (this.details[part] && !(chatIsTop && this.#isFromOffice)) this.stepBack(part);
    else if (chatIsTop) this.closeChat();
    else this.closeSheet();
    return isOpen;
  }

  // drawn out it leaves the head its room, in a narrow window the chat is all of it
  get dockWidth(): number {
    if (this.width < narrowWidth) return this.width;
    return this.wide && this.canWiden ? this.#widest : this.#size.dock;
  }

  get canWiden(): boolean {
    return this.#widest > this.#size.dock;
  }

  // what head and foot move aside by, in a narrow window the chat lies over them
  get dockSpace(): number {
    return this.chat && this.width >= narrowWidth ? this.dockWidth : 0;
  }

  // a low sheet leaves the upper part of a narrow window to the office
  get low(): boolean {
    return this.width < narrowWidth && !this.chat && Boolean(this.panel?.low);
  }

  get lowHeight(): number {
    return Math.round(this.height * lowShare);
  }

  get covers(): boolean {
    return this.width < narrowWidth && !this.low && (this.sheet !== null || this.chat !== null);
  }

  get coversFoot(): boolean {
    return this.covers || this.low;
  }

  get squeezed(): boolean {
    const { left, right } = this.cover;
    return this.width > 0 && this.width - left - right < sliver;
  }

  get cover(): Cover {
    const { head, foot, margin, sheet, sheetWide } = this.#size;
    const width = this.panel?.width === 'wide' ? sheetWide : sheet;
    const left = this.panel && !this.low ? Math.min(margin + width, this.width) : 0;
    const chat = this.chat ? this.dockWidth : 0;
    return {
      top: Math.max(head, this.headSpace),
      right: Math.min(chat, this.width - left),
      bottom: Math.max(foot, this.footSpace, this.low ? this.lowHeight : 0),
      left,
    };
  }

  #forget(part: Part): void {
    const { [part]: _gone, ...others } = this.details;
    this.details = others;
  }

  get #widest(): number {
    return Math.min(this.#size.dockWide, this.width - headRoom);
  }

  get #size(): Sizes {
    return (this.#known ??= this.#sizes());
  }
}

export const layout = new Layout();
