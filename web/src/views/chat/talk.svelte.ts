import type { Outbox } from '../../parts/outbox.svelte';
import { newChat, type ChatStore } from './chats.svelte';

// which talk the chat shows, and what goes along when a new topic is born
export class Talk {
  // nothing: the newest, as long as nothing is chosen
  #picked = $state<string | null>();
  #opened = $state<string>();
  // the new topic shows because the message of the line below is still on its way
  #following = false;
  #closed = false;
  #chats: ChatStore;
  #outbox: Outbox;

  constructor(chats: ChatStore, box: Outbox) {
    this.#chats = chats;
    this.#outbox = box;
  }

  get selected(): string | null {
    return this.#picked !== undefined ? this.#picked : (this.#opened ?? null);
  }

  offer(newest: string | undefined): void {
    this.#opened ??= newest;
  }

  pick(id: string | null): void {
    this.#leave();
    this.#picked = id;
    this.#following = false;
  }

  touched(): void {
    if (this.#picked === undefined) this.#picked = this.selected;
  }

  // what the line below says about the topic it makes
  follow({ chatId, typed }: { chatId: string | null; typed?: string }): void {
    if (chatId === null) {
      this.#chats.stayNew('line');
      if (this.#picked !== undefined) return;
      const draft = this.#chats.draft(newChat);
      this.#following = !draft.text && !draft.files.length;
      this.#picked = null;
      return;
    }
    this.#outbox.opening = undefined;
    if (typed) this.#chats.draft(chatId).add(typed);
    this.#chats.born(chatId, 'line');
    if (this.#picked === undefined) this.#picked = chatId;
    else if (this.#following) this.sent(newChat, chatId);
    this.#following = false;
  }

  // the answer to what the field sent
  sent(from: string, to: string): void {
    if (this.#closed || from !== newChat || this.selected !== null || this.#chats.leftNew) return;
    this.#chats.move(from, to);
    this.#picked = to;
  }

  close(): void {
    this.#leave();
    this.#closed = true;
  }

  // what stands in the field now belongs to the topic on its way, what comes later does not
  #leave(): void {
    if (this.selected !== null) return;
    if (this.#following && this.#outbox.opening?.chatId === null) this.#chats.leaveNew('line');
    if (this.#chats.draft(newChat).sending) this.#chats.leaveNew('field');
  }
}
