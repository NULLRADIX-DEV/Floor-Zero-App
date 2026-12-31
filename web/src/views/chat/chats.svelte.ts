import { SvelteMap, SvelteSet } from 'svelte/reactivity';
import { live, type Live } from '../../api/live.svelte';
import type { ChatEntry } from '../../api/types.gen';
import { failed, failures } from '../../parts/failures';
import { firstArrived, Outbox, outbox, without, type Stranded } from '../../parts/outbox.svelte';
import { Draft, type Taken } from './draft.svelte';
import { tooLarge, upload, type Upload } from './upload';

export const newChat = 'new';
export const sizeLimit = 50 * 1024 * 1024;

export type LoadState = 'loading' | 'ready' | 'failed';
// who sends the message of a new topic: its field or the line below
export type Sender = 'field' | 'line';

const fileMissing = 'Eine Datei fehlt noch. Lade sie noch einmal hoch oder entferne sie.';

export const inOrder = (one: ChatEntry, other: ChatEntry) =>
  Date.parse(one.at) - Date.parse(other.at) || one.id.localeCompare(other.id);

export class ChatStore {
  readonly pending = new SvelteSet<string>();
  #timelines = new SvelteMap<string, SvelteMap<string, ChatEntry>>();
  #states = new SvelteMap<string, LoadState>();
  // chats a page has come for, they keep their oldest entry
  #loaded = new Set<string>();
  // what stood in the new topic when it was left while one was born, per sender
  #left = new Map<Sender, { text: string; files: string; spent?: boolean }>();
  // the id before which older entries wait
  #older = new SvelteMap<string, string>();
  #olderStates = new SvelteMap<string, 'loading' | 'failed'>();
  #chatOf = new Map<string, string>();
  #drafts = new Map<string, Draft>();
  #read = new Map<string, string>();
  #live: Pick<Live, 'call' | 'onFlow'>;
  #upload: Upload;
  #outbox: Outbox;

  constructor(
    source: Pick<Live, 'call' | 'onFlow'> = live,
    send: Upload = upload,
    box = new Outbox(source),
  ) {
    this.#outbox = box;
    this.#live = source;
    this.#upload = send;
    source.onFlow('chat', (entries) => entries.forEach((entry) => this.#arrived(entry)));
  }

  entries(chat: string): ChatEntry[] {
    return [...(this.#timelines.get(chat)?.values() ?? [])].sort(inOrder);
  }

  state(chat: string): LoadState {
    return this.#states.get(chat) ?? 'loading';
  }

  more(chat: string): boolean {
    return this.#older.has(chat);
  }

  older(chat: string): 'loading' | 'failed' | undefined {
    return this.#olderStates.get(chat);
  }

  draft(chat: string): Draft {
    let draft = this.#drafts.get(chat);
    if (!draft) this.#drafts.set(chat, (draft = new Draft((id) => this.#outbox.forget(id))));
    return draft;
  }

  async load(chat: string): Promise<void> {
    const before = new Map(this.#timelines.get(chat));
    const oldest = this.#loaded.has(chat) ? this.entries(chat)[0] : undefined;
    if (!before.size) this.#states.set(chat, 'loading');
    try {
      const page = await this.#pageDownTo(chat, oldest);
      const now = this.#timelines.get(chat);
      const inPage = new Set(page.entries.map((entry) => entry.id));
      for (const [id, entry] of before)
        if (!inPage.has(id) && !this.pending.has(id) && now?.get(id) === entry) this.#remove(id);
      // what changed while the page was on its way is newer than the page
      for (const entry of page.entries)
        if (this.#settle(entry) || now?.get(entry.id) === before.get(entry.id)) this.#put(entry);
      this.#cursor(chat, page);
      this.#states.set(chat, 'ready');
      this.#loaded.add(chat);
    } catch {
      this.#states.set(chat, 'failed');
    }
  }

  async loadOlder(chat: string): Promise<void> {
    const before = this.#older.get(chat);
    if (before === undefined || this.older(chat) === 'loading') return;
    this.#olderStates.set(chat, 'loading');
    try {
      const page = await this.#live.call('chat.page', { chatId: chat, before });
      // a fresh load has moved the place meanwhile
      if (this.#older.get(chat) !== before) return;
      for (const entry of page.entries) {
        this.#settle(entry);
        if (!this.#chatOf.has(entry.id)) this.#put(entry);
      }
      this.#cursor(chat, page);
    } catch {
      if (this.#older.get(chat) === before) this.#olderStates.set(chat, 'failed');
    } finally {
      if (this.older(chat) === 'loading') this.#olderStates.delete(chat);
    }
  }

  // the newest page, and older ones until what was shown is covered
  async #pageDownTo(chat: string, oldest: ChatEntry | undefined) {
    let page = await this.#live.call('chat.page', { chatId: chat, before: null });
    while (oldest && page.more && page.entries[0] && inOrder(page.entries[0], oldest) > 0) {
      const older = await this.#live.call('chat.page', {
        chatId: chat,
        before: page.entries[0].id,
      });
      page = { entries: [...older.entries, ...page.entries], more: older.more };
    }
    return page;
  }

  async read(chat: string, newest: string): Promise<void> {
    if (this.#read.get(chat) === newest) return;
    this.#read.set(chat, newest);
    await this.#live.call('chat.read', { chatId: chat }).catch(() => this.#read.delete(chat));
  }

  attach(chat: string, files: Iterable<File>): void {
    for (const file of files) this.#attach(chat, file);
  }

  detach(chat: string, key: string): void {
    const draft = this.draft(chat);
    draft.files.find((file) => file.key === key)?.stop();
    draft.files = draft.files.filter((file) => file.key !== key);
    this.#tidy(draft);
    draft.emptied();
  }

  // what was written while a new topic was born goes along
  move(from: string, to: string): void {
    const source = this.draft(from);
    const goal = this.draft(to);
    goal.add(source.text);
    goal.files.push(...source.files);
    source.take();
  }

  // the answer to the field must not switch a view that has left
  get leftNew(): boolean {
    return this.#left.has('field');
  }

  leaveNew(by: Sender): void {
    // the first leaving counts, what is written after coming back is new
    if (!this.#left.has(by)) this.#left.set(by, this.#inNew());
  }

  // the new topic was left meanwhile: only an untouched field goes along
  born(chat: string, by: Sender): void {
    const left = this.#left.get(by);
    if (!left || left.spent) return;
    left.spent = true;
    const { text, files } = this.#inNew();
    if (left.text === text && left.files === files) this.move(newChat, chat);
  }

  // another new topic is on its way, nothing has been left for it
  stayNew(by: Sender): void {
    this.#left.delete(by);
  }

  #inNew() {
    const { text, files } = this.draft(newChat);
    return { text, files: String(files.map((file) => file.key)) };
  }

  // a message of the line below failed under the open chat
  adopt({ id, text, typed, problem }: Stranded): void {
    const draft = this.draft(newChat);
    draft.text = [text, typed, draft.text].filter(Boolean).join('\n');
    draft.failed(id, text, problem);
    this.stayNew('line');
    const sent = { order: 0, text, projects: [], planFirst: false, files: [] };
    this.#outbox.adopt(id, () => this.#landed(draft, id, text, sent));
  }

  // answers the chat the text stands in, nothing if it did not get there
  async send(key: string): Promise<string | undefined> {
    const draft = this.draft(key);
    const text = draft.text.trim();
    if (draft.files.some((file) => file.problem)) {
      draft.problem = fileMissing;
      return;
    }
    const hasFiles = draft.files.some((file) => file.id);
    // one new topic at a time, also while the line below makes it
    const isMaking = draft.sending || this.#outbox.opening?.chatId === null;
    if ((!text && !hasFiles) || draft.uploading || (key === newChat && isMaking)) return;

    const taken = draft.take();
    const request = this.#outbox.request({
      chatId: key === newChat ? null : key,
      text,
      projectIds: taken.projects,
      fileIds: taken.files.flatMap((file) => file.id ?? []),
      planFirst: taken.planFirst,
    });
    const { id } = request;
    draft.sending = true;
    if (key === newChat) this.stayNew('field');
    this.pending.add(id);
    this.#put(ownEntry(id, key, text));
    try {
      const said = await this.#outbox.send(request, () => this.#landed(draft, id, text, taken));
      if ('problem' in said) {
        this.pending.delete(id);
        this.#remove(id);
        draft.putBack(taken);
        draft.failed(id, text, said.problem);
        if (key === newChat) this.stayNew('field');
        return undefined;
      }
      if (this.pending.delete(id) && 'entry' in said) this.#put(said.entry);
      if (key === newChat) this.born(said.chatId, 'field');
      return said.chatId;
    } finally {
      draft.sending = false;
    }
  }

  // only what was sent leaves, what was chosen since stays
  #landed(draft: Draft, id: string, text: string, sent: Taken): void {
    draft.landed(id);
    const rest = without(draft.text, text);
    draft.text = rest ?? draft.text;
    draft.files = draft.files.filter((file) => !sent.files.some(({ key }) => key === file.key));
    if (!draft.text) {
      if (String(draft.projects) === String(sent.projects)) draft.projects = [];
      if (draft.planFirst === sent.planFirst) draft.planFirst = false;
    }
    draft.problem = rest === undefined ? firstArrived : draft.doubt;
  }

  #tidy(draft: Draft): void {
    if (draft.problem === fileMissing && !draft.files.some((file) => file.problem))
      draft.problem = undefined;
  }

  #attach(chat: string, file: File): void {
    const draft = this.draft(chat);
    const stop = new AbortController();
    draft.files.push({
      key: crypto.randomUUID(),
      name: file.name,
      size: file.size,
      progress: 0,
      problem: file.size > sizeLimit ? tooLarge : undefined,
      stop: () => stop.abort(),
    });
    // the proxy, so that progress is seen
    const added = draft.files.at(-1)!;
    if (added.problem) return;
    const start = () => {
      added.problem = added.retry = undefined;
      added.progress = 0;
      this.#tidy(draft);
      this.#upload(chat, file, (part) => (added.progress = part), stop.signal).then(
        (id) => (added.id = id),
        (error) => {
          added.problem = failed(failures.upload)(error);
          added.retry = start;
        },
      );
    };
    start();
  }

  #settle(entry: ChatEntry): boolean {
    this.#outbox.arrived(entry);
    return this.pending.delete(entry.id);
  }

  #arrived(entry: ChatEntry): void {
    this.#settle(entry);
    this.#put(entry);
  }

  #put(entry: ChatEntry): void {
    if (this.#chatOf.get(entry.id) !== entry.chatId) this.#remove(entry.id);
    let timeline = this.#timelines.get(entry.chatId);
    if (!timeline) this.#timelines.set(entry.chatId, (timeline = new SvelteMap()));
    timeline.set(entry.id, entry);
    this.#chatOf.set(entry.id, entry.chatId);
  }

  #remove(id: string): void {
    const chat = this.#chatOf.get(id);
    if (chat !== undefined) this.#timelines.get(chat)?.delete(id);
    this.#chatOf.delete(id);
  }

  #cursor(chat: string, { entries, more }: { entries: readonly ChatEntry[]; more: boolean }): void {
    this.#olderStates.delete(chat);
    if (more && entries[0]) this.#older.set(chat, entries[0].id);
    else this.#older.delete(chat);
  }
}

function ownEntry(id: string, chatId: string, text: string): ChatEntry {
  return {
    id,
    chatId,
    at: new Date().toISOString(),
    kind: 'text',
    sender: 'ceo',
    personId: null,
    text,
    read: false,
    question: null,
    approval: null,
    plan: null,
    preview: null,
  };
}

export const chats = new ChatStore(live, upload, outbox);
