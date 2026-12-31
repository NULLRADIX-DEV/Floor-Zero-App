import type { LiveSource } from '../../src/api/source';
import type { ChatEntry } from '../../src/api/types.gen';
import { pushingSample } from './pushing';

const id = (group: number, number: number) =>
  `00000000-0000-4000-80${String(group).padStart(2, '0')}-${String(number).padStart(12, '0')}`;

export const kai = id(1, 3);
export const paul = id(1, 7);
export const csv = id(2, 1);

export function entry(key: string, chatId: string, over: Partial<ChatEntry> = {}): ChatEntry {
  return {
    id: key,
    chatId,
    at: new Date(2026, 0, 15, 13, 0).toISOString(),
    kind: 'text',
    sender: 'person',
    personId: kai,
    text: key,
    read: true,
    question: null,
    approval: null,
    plan: null,
    preview: null,
    ...over,
  };
}

// The sample company, whose answers a test can replace and which sends what a test says
export function chatHost() {
  const { source: sample, push } = pushingSample();
  const calls: [string, unknown][] = [];
  const answers: Record<string, (request: never) => unknown> = {};
  const source: LiveSource = {
    follow: sample.follow,
    call: (async (name: Parameters<LiveSource['call']>[0], request: never) => {
      calls.push([name, request]);
      return answers[name] ? answers[name](request) : sample.call(name, request);
    }) as LiveSource['call'],
  };
  return {
    source,
    answers,
    requests: <T = Record<string, unknown>>(name: string) =>
      calls.filter(([called]) => called === name).map(([, request]) => request as T),
    arrive(...items: ChatEntry[]): void {
      push({ name: 'chat', items, removed: [] });
    },
  };
}
