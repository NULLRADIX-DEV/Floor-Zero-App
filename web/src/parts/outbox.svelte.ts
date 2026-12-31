import { live, type Live } from '../api/live.svelte';
import type { ChatEntry, SayAnswer, SayRequest } from '../api/types.gen';
import { isUnanswered } from './calls.svelte';

export type Message = Omit<SayRequest, 'id'>;
export type Said = SayAnswer | { chatId: string } | { problem: string };
export type Stranded = { id: string; text: string; problem: string; typed?: string };

const notSent = 'Nicht gesendet. Versuch es noch einmal.';
export const maybeArrived = 'Keine Antwort, vielleicht ist es schon angekommen.';
export const firstArrived = 'Die erste Fassung ist angekommen.';

// the text without the sent lines, nothing if they are not in it as they were
export function without(text: string, part: string): string | undefined {
  if (!part) return text;
  const all = `\n${text}\n`;
  const at = all.indexOf(`\n${part}\n`);
  if (at < 0) return undefined;
  return (all.slice(0, at) + all.slice(at + part.length + 1)).slice(1, -1);
}

const contentOf = ({ chatId, text, projectIds, fileIds, planFirst }: Message) =>
  JSON.stringify([chatId, text, [...projectIds].sort(), fileIds, planFirst]);

// one id belongs to one content, as long as that has not arrived
export class Outbox {
  // the talk the line below opens, null while its message is on the way
  opening = $state.raw<{ chatId: string | null; typed?: string }>();
  // a failed message of the line below the open chat has to take over
  stranded = $state.raw<Stranded>();
  // told of every sentence as it leaves, and later whether the host has taken it
  said?: (request: SayRequest, taken: Promise<boolean>) => void;
  // while the answer is out: the chat its entry came in
  #onWay = new Map<string, { chatId?: string; took: (isTaken: boolean) => void }>();
  #failed = new Map<string, { content: string; landed: () => void }>();
  #source: Pick<Live, 'call' | 'onFlow'>;

  constructor(source: Pick<Live, 'call' | 'onFlow'> = live) {
    this.#source = source;
    source.onFlow('chat', (entries) => entries.forEach((entry) => this.arrived(entry)));
  }

  request(message: Message): SayRequest {
    const content = contentOf(message);
    const id = [...this.#failed].find(([, failed]) => failed.content === content)?.[0];
    if (id !== undefined) this.#failed.delete(id);
    return { ...message, id: id ?? crypto.randomUUID() };
  }

  // landed runs if a failed message turns out to be there after all
  async send(request: SayRequest, landed: () => void): Promise<Said> {
    let took: (isTaken: boolean) => void = () => {};
    this.said?.(request, new Promise((resolve) => (took = resolve)));
    const onWay: { chatId?: string; took: typeof took } = { took };
    this.#onWay.set(request.id, onWay);
    try {
      const answer = await this.#source.call('chat.say', request);
      onWay.took(true);
      return answer;
    } catch (error) {
      const { chatId } = onWay;
      if (chatId !== undefined) return { chatId };
      onWay.took(false);
      this.#failed.set(request.id, { content: contentOf(request), landed });
      const { code, message } = error as { code?: string; message: string };
      // a broken answer or a silent database leave it open
      if (isUnanswered(error) || code === 'failed' || code === 'database')
        return { problem: maybeArrived };
      return { problem: code === 'refused' ? message : notSent };
    } finally {
      this.#onWay.delete(request.id);
    }
  }

  // nobody holds the text any more
  forget(id: string): void {
    this.#failed.delete(id);
  }

  // who holds the failed text now hears that it is there after all
  adopt(id: string, landed: () => void): void {
    const failed = this.#failed.get(id);
    if (failed) failed.landed = landed;
  }

  arrived({ id, chatId }: ChatEntry): void {
    const onWay = this.#onWay.get(id);
    if (onWay) {
      onWay.chatId = chatId;
      onWay.took(true);
    }
    const failed = this.#failed.get(id);
    this.#failed.delete(id);
    failed?.landed();
  }
}

export const outbox = new Outbox();
