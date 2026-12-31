import { firstArrived, outbox, type Outbox } from './outbox.svelte';

// what the line below holds while the chat is closed
export class Line {
  #text = $state('');
  // the sentence the host has not taken yet
  waiting = $state<string>();
  problem = $state<string>();
  #failed?: string;
  #outbox: Outbox;

  constructor(box: Outbox = outbox) {
    this.#outbox = box;
  }

  get text(): string {
    return this.#text;
  }

  get sending(): boolean {
    return this.waiting !== undefined;
  }

  // emptied by hand, the same words later are a new message
  set text(value: string) {
    this.#text = value;
    if (!value.trim() && this.#failed) this.#outbox.forget(this.#failed);
  }

  // true: the topic is born and the chat shall show it
  async send(isChatOpen: () => boolean): Promise<boolean> {
    const sent = this.text.trim();
    if (this.sending || !sent) return false;
    this.waiting = sent;
    this.#text = '';
    this.problem = undefined;
    const request = this.#outbox.request({
      chatId: null,
      text: sent,
      projectIds: [],
      fileIds: [],
      planFirst: false,
    });
    this.#outbox.opening = { chatId: null };
    const said = await this.#outbox.send(request, () => this.#landed(sent));
    this.waiting = undefined;
    const typed = this.text.trim();
    this.#text = '';
    if (!('problem' in said)) {
      this.#outbox.opening = { chatId: said.chatId, typed };
      return true;
    }
    this.#outbox.opening = undefined;
    // under an open chat the line is hidden, the chat takes the text over
    if (isChatOpen())
      this.#outbox.stranded = { id: request.id, text: sent, typed, problem: said.problem };
    else {
      this.#failed = request.id;
      this.#text = [sent, typed].filter(Boolean).join(' ');
      this.problem = said.problem;
    }
    return false;
  }

  // one line, what was typed on stands behind what was sent
  #landed(sent: string): void {
    const text = this.text.trim();
    const isFirst = text === sent || text.startsWith(`${sent} `);
    if (isFirst) this.#text = text.slice(sent.length + 1);
    this.problem = isFirst ? undefined : firstArrived;
  }
}
