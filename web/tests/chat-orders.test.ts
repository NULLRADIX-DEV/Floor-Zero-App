// Random orders of typing, sending, answering and looking around, the same on every run
import { expect, test } from 'vitest';
import { CallProblem } from '../src/api/call';
import type { ChatEntry, SayRequest } from '../src/api/types.gen';
import { Line } from '../src/parts/line.svelte';
import { firstArrived, maybeArrived, Outbox } from '../src/parts/outbox.svelte';
import { ChatStore, newChat } from '../src/views/chat/chats.svelte';
import { Talk } from '../src/views/chat/talk.svelte';

const runs = 4000;

function random(seed: number) {
  let state = seed;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let mixed = Math.imul(state ^ (state >>> 15), 1 | state);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}

const wordsOf = (text: string) => text.match(/[wf]\d+/g) ?? [];
const settle = async () => {
  for (let turn = 0; turn < 8; turn += 1) await null;
};

type Row = ChatEntry & { files: string[] };
type Answer = (how?: 'fail') => void;

async function play(seed: number) {
  const next = random(seed);
  const oneOf = <T>(list: readonly T[]) => list[Math.floor(next() * list.length)]!;
  const trail: string[] = [];

  // the host: what it has, what it has not sent along the flow yet, and what waits for an answer
  const rows: Row[] = [];
  let flowing: Row[] = [];
  const waiting: Answer[] = [];
  const uploads: (() => void)[] = [];
  const handlers = new Set<(entries: readonly ChatEntry[]) => void>();
  let born = 0;

  function written(request: SayRequest): Row {
    let row = rows.find((one) => one.id === request.id);
    if (row) return row;
    row = {
      id: request.id,
      chatId: request.chatId ?? `born${(born += 1)}`,
      at: new Date(Date.UTC(2026, 0, 15, 0, rows.length)).toISOString(),
      kind: 'text',
      sender: 'ceo',
      personId: null,
      text: request.text,
      read: false,
      question: null,
      approval: null,
      plan: null,
      preview: null,
      files: [...request.fileIds],
    };
    rows.push(row);
    flowing.push(row);
    return row;
  }

  const source = {
    onFlow: (_name: string, handler: (entries: readonly ChatEntry[]) => void) => {
      handlers.add(handler);
      return () => handlers.delete(handler);
    },
    call: (name: string, request: SayRequest) =>
      new Promise((done, fail) => {
        if (name === 'chat.page') {
          const chat = (request as unknown as { chatId: string }).chatId;
          const entries = rows.filter((row) => row.chatId === chat);
          return void waiting.push((how) =>
            how ? fail(new CallProblem('offline')) : done({ entries, more: false }),
          );
        }
        if (name !== 'chat.say') return done({});
        waiting.push((how) => {
          const code = oneOf(['offline', 'refused', 'database', 'failed'] as const);
          if (how) return fail(new CallProblem(code));
          const row = written(request);
          waiting.push((lost) =>
            lost ? fail(new CallProblem('offline')) : done({ chatId: row.chatId, entry: row }),
          );
        });
      }),
  } as never;

  const box = new Outbox(source);
  const store = new ChatStore(
    source,
    (_chat, file) =>
      new Promise((done, fail) =>
        uploads.push(() => (next() < 0.2 ? fail(new CallProblem('offline')) : done(file.name))),
      ),
    box,
  );
  const line = new Line(box);
  let talk: Talk | undefined;

  // every word and where it was written, for the new topic also how often it was chosen anew
  const words = new Map<string, { home: string; round: number }>();
  const roundOf = new Map<string, number>();
  let round = 0;
  let counted = 0;
  // words that went out again after the CEO was told they may be there already
  const told = new Set<string>();
  const sentBefore = new Set<string>();
  const warned = (problem: string | undefined) =>
    problem === maybeArrived || problem === firstArrived;
  function going(text: string, files: string[], problem: string | undefined) {
    for (const word of [...wordsOf(text), ...files]) {
      if (sentBefore.has(word) && warned(problem)) told.add(word);
      sentBefore.add(word);
    }
  }

  const drafts = () =>
    [newChat, 'A', 'B', ...Array.from({ length: born }, (_, index) => `born${index + 1}`)].map(
      (key) => [key, store.draft(key)] as const,
    );
  const keyNow = () => (talk ? (talk.selected ?? newChat) : undefined);

  function type(): void {
    const word = `w${(counted += 1)}`;
    const key = keyNow();
    if (key === undefined) {
      line.text = line.text ? `${line.text} ${word}` : word;
      words.set(word, { home: 'line', round });
      return void trail.push(`line types ${word}`);
    }
    const draft = store.draft(key);
    draft.text = draft.text ? `${draft.text}\n${word}` : word;
    words.set(word, { home: key, round });
    trail.push(`type ${key} ${word}`);
  }

  function send(): void {
    const key = keyNow();
    if (key === undefined) {
      if (line.sending || !line.text.trim()) return;
      going(line.text, [], line.problem);
      trail.push(`line sends [${line.text}]`);
      const sent = line.text.trim();
      void line
        .send(() => talk !== undefined)
        .then((isBorn) => {
          const row = rows.find((one) => one.text === sent);
          if (row) roundOf.set(row.chatId, -1);
          if (isBorn && !talk) open();
        });
      return;
    }
    const draft = store.draft(key);
    const isBusy =
      draft.uploading ||
      draft.files.some((file) => file.problem) ||
      (key === newChat && (draft.sending || box.opening?.chatId === null));
    if (isBusy || (!draft.text.trim() && !draft.files.length)) return;
    going(
      draft.text,
      draft.files.map((file) => file.name),
      draft.problem,
    );
    trail.push(`send ${key} [${draft.text.replace(/\n/g, '|')}]`);
    const view = talk!;
    const at = round;
    void store.send(key).then((to) => {
      if (to === undefined) return;
      if (key === newChat && !roundOf.has(to)) roundOf.set(to, at);
      view.sent(key, to);
    });
  }

  function open(): void {
    talk = new Talk(store, box);
    talk.offer('A');
    trail.push('chat opens');
  }

  // what the effects of Chat.svelte do
  function effects(): void {
    if (!talk) return;
    if (box.opening) talk.follow(box.opening);
    if (box.stranded) {
      store.adopt(box.stranded);
      box.stranded = undefined;
    }
  }

  const steps = 14 + Math.floor(next() * 26);
  for (let step = 0; step < steps; step += 1) {
    const roll = next();
    if (roll < 0.22) type();
    else if (roll < 0.26 && talk) {
      const name = `f${(counted += 1)}`;
      store.attach(keyNow()!, [{ name, size: 1 } as File]);
      words.set(name, { home: keyNow()!, round });
      trail.push(`attach ${keyNow()} ${name}`);
    } else if (roll < 0.3 && uploads.length) uploads.shift()!();
    else if (roll < 0.48) send();
    else if (roll < 0.7 && waiting.length) {
      const [answer] = waiting.splice(Math.floor(next() * waiting.length), 1);
      const how = next() < 0.35 ? 'fail' : undefined;
      trail.push(`answer ${how ?? 'ok'}`);
      answer!(how);
    } else if (roll < 0.76 && flowing.length) {
      const batch = flowing;
      flowing = [];
      trail.push(`flow ${batch.map((row) => row.text.replace(/\n/g, '|'))}`);
      for (const handler of handlers) handler(batch.map((row) => ({ ...row })));
    } else if (roll < 0.8) {
      flowing = [];
      void store.load(oneOf(['A', 'B']));
      trail.push('fresh start, the flow is gone');
    } else if (roll < 0.88) {
      if (!talk) open();
      else {
        talk.close();
        talk = undefined;
        round += 1;
        trail.push('chat closes');
      }
    } else if (roll < 0.97 && talk) {
      const id = oneOf([null, 'A', 'B', ...(born ? [`born${born}`] : [])]);
      talk.pick(id);
      round += 1;
      trail.push(`pick ${id}`);
    } else if (talk) {
      // the field is emptied by hand, its words are gone for good
      const draft = store.draft(keyNow()!);
      if (draft.files.length) continue;
      for (const word of wordsOf(draft.text)) words.delete(word);
      draft.text = '';
      trail.push(`empty ${keyNow()}`);
    }
    effects();
    await settle();
    effects();
  }

  // everything comes to rest
  for (let turn = 0; turn < 40 && (waiting.length || uploads.length); turn += 1) {
    for (const upload of uploads.splice(0)) upload();
    for (const answer of waiting.splice(0)) answer();
    await settle();
    effects();
  }
  for (const handler of handlers) handler(rows.map((row) => ({ ...row })));
  await settle();

  const wrong: string[] = [];
  const everywhere = new Map<string, string[]>();
  const found = (text: string, files: string[], place: string) => {
    for (const word of [...wordsOf(text), ...files])
      everywhere.set(word, [...(everywhere.get(word) ?? []), place]);
  };
  for (const row of rows) found(row.text, row.files, row.chatId);
  for (const [key, draft] of drafts())
    found(
      draft.text,
      draft.files.map((file) => file.name),
      key,
    );
  found(line.text, [], 'line');
  const isToldNow = (word: string) =>
    warned(line.problem) ||
    drafts().some(([, draft]) => draft.text.includes(word) && warned(draft.problem));

  for (const [word, { home, round: written }] of words) {
    const places = everywhere.get(word) ?? [];
    if (!places.length) wrong.push(`lost ${word}`);
    if (places.length > 1 && !told.has(word) && !isToldNow(word))
      wrong.push(`doubled ${word} at ${places}`);
    for (const place of places) {
      const isBorn = place.startsWith('born');
      const isRight =
        home === newChat || home === 'line'
          ? isBorn || place === newChat || (home === 'line' && place === 'line')
          : place === home;
      // words of a topic chosen anew never join the one that was on its way
      const sent = rows.some(
        (row) => row.chatId === place && [...wordsOf(row.text), ...row.files].includes(word),
      );
      const at = roundOf.get(place);
      const joined = home === newChat && isBorn && !sent && at !== -1 && at !== written;
      if (!isRight || joined) wrong.push(`wrong talk ${word} of ${home} at ${place}`);
    }
  }
  if (store.pending.size) wrong.push('still pending');
  if (store.entries(newChat).length) wrong.push('entry of no chat');
  return { wrong, trail };
}

test('random_orders_lose_nothing_double_nothing_and_keep_the_talk', async () => {
  for (let seed = 1; seed <= runs; seed += 1) {
    const { wrong, trail } = await play(seed);
    expect(wrong, `seed ${seed}\n${trail.join('\n')}`).toEqual([]);
  }
});
