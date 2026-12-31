import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { CallProblem } from '../src/api/call';
import type { AppCalls, ChatEntry } from '../src/api/types.gen';
import { Line } from '../src/parts/line.svelte';
import { toHtml } from '../src/parts/markdown';
import { Outbox } from '../src/parts/outbox.svelte';
import { ChatStore, newChat, sizeLimit } from '../src/views/chat/chats.svelte';
import { Talk } from '../src/views/chat/talk.svelte';
import { upload } from '../src/views/chat/upload';
import { held } from './support/held';

type Say = AppCalls['chat.say']['request'];

let flow: (items: readonly ChatEntry[]) => void;
let calls: [string, unknown][];
let answer: (name: string, request: never) => Promise<unknown>;
let uploads: string[];
let store: ChatStore;

const entry = (id: string, over: Partial<ChatEntry> = {}): ChatEntry => ({
  id,
  chatId: 'topic',
  at: '2026-01-15T13:00:00.000Z',
  kind: 'text',
  sender: 'person',
  personId: null,
  text: id,
  read: false,
  question: null,
  approval: null,
  plan: null,
  preview: null,
  ...over,
});
const sent = (request: Say): ChatEntry =>
  entry(request.id, { chatId: request.chatId ?? 'born', sender: 'ceo', text: request.text });
const said = () =>
  calls.filter(([name]) => name === 'chat.say').map(([, request]) => request as Say);
const texts = (chat: string) => store.entries(chat).map((one) => one.text);
const accept = async (_name: string, request: never) => ({
  chatId: (request as Say).chatId ?? 'born',
  entry: sent(request),
});
const refuse = async () => {
  throw new CallProblem('offline');
};
const write = (chat: string, text: string) => (store.draft(chat).text = text);

beforeEach(() => {
  calls = [];
  uploads = [];
  answer = accept;
  store = new ChatStore(
    {
      call: (async (name: string, request: never) => {
        calls.push([name, request]);
        return answer(name, request);
      }) as never,
      onFlow: ((_name: string, handler: typeof flow) => {
        flow = handler;
        return () => {};
      }) as never,
    },
    async (_chat, file) => {
      uploads.push(file.name);
      return `id-${file.name}`;
    },
  );
});

test('sent_text_appears_at_once_and_stays_once', async () => {
  write('topic', 'Hallo');
  const sending = store.send('topic');

  expect(texts('topic')).toEqual(['Hallo']);
  expect(store.pending.has(said()[0]!.id)).toBe(true);
  expect(store.draft('topic').text).toBe('');
  flow([sent(said()[0]!)]);
  await sending;
  expect(texts('topic')).toEqual(['Hallo']);
  expect(store.pending.size).toBe(0);
});

test('entry_of_a_new_topic_moves_to_its_chat', async () => {
  write(newChat, 'Hallo');

  expect(await store.send(newChat)).toBe('born');
  expect(said()[0]!.chatId).toBeNull();
  expect(texts(newChat)).toEqual([]);
  expect(texts('born')).toEqual(['Hallo']);
});

test('entry_that_changes_the_chat_leaves_the_old_one', () => {
  flow([entry('a')]);
  flow([entry('a', { chatId: 'other' })]);

  expect(texts('topic')).toEqual([]);
  expect(texts('other')).toEqual(['a']);
});

test('failed_text_goes_back_into_the_field', async () => {
  answer = refuse;
  write('topic', 'Hallo');
  await store.send('topic');

  expect(texts('topic')).toEqual([]);
  expect(store.draft('topic').text).toBe('Hallo');
  expect(store.draft('topic').problem).toBe('Keine Antwort, vielleicht ist es schon angekommen.');
});

test('sending_again_uses_the_same_id', async () => {
  answer = refuse;
  write('topic', 'Hallo');
  await store.send('topic');
  await store.send('topic');
  write('topic', 'Hallo du');
  await store.send('topic');

  const ids = said().map((request) => request.id);
  expect(ids[1]).toBe(ids[0]);
  expect(ids[2]).not.toBe(ids[0]);
});

test('text_that_arrived_after_all_leaves_the_field', async () => {
  answer = refuse;
  write('topic', 'Hallo');
  await store.send('topic');
  flow([sent(said()[0]!)]);

  expect(store.draft('topic')).toMatchObject({ text: '', problem: undefined });
});

test('no_project_means_all', async () => {
  write(newChat, 'Hallo');
  await store.send(newChat);

  expect(said()[0]!.projectIds).toEqual([]);
});

test('read_mark_follows', async () => {
  await store.read('topic', 'a');
  await store.read('topic', 'a');
  await store.read('topic', 'b');

  expect(calls.map(([name]) => name)).toEqual(['chat.read', 'chat.read']);
});

test('page_is_merged_by_id_and_sorted_by_time', async () => {
  flow([entry('b', { at: '2026-01-15T13:02:00.000Z' })]);
  answer = async () => ({
    entries: [entry('a'), entry('b', { at: '2026-01-15T13:02:00.000Z' })],
    more: true,
  });
  await store.load('topic');

  expect(texts('topic')).toEqual(['a', 'b']);
  expect(store.more('topic')).toBe(true);
});

test('too_large_file_is_refused_before_sending', async () => {
  const big = new File([], 'film.mp4');
  Object.defineProperty(big, 'size', { value: sizeLimit + 1 });
  store.attach('topic', [big, new File(['a'], 'liste.csv')]);

  expect(uploads).toEqual(['liste.csv']);
  expect(store.draft('topic').files[0]!.problem).toMatch(/50 MB/);
  await Promise.resolve();
  write('topic', 'Hier');
  await store.send('topic');
  expect(said()).toEqual([]);
  store.detach('topic', store.draft('topic').files[0]!.key);
  await store.send('topic');
  expect(said()[0]!.fileIds).toEqual(['id-liste.csv']);
});

const file = (name: string) => new File(['a'], name);
const attached = () => new Promise((done) => setTimeout(done));
const offline = () => new CallProblem('offline');
const lines = (from: number, to: number, more: boolean) => ({
  entries: Array.from({ length: to - from + 1 }, (_, index) =>
    entry(`e${from + index}`, { at: new Date(2026, 0, 15, 0, from + index).toISOString() }),
  ),
  more,
});

test.for(['flow', 'page'])('typed_on_while_it_failed_is_not_sent_twice by %s', async (way) => {
  const say = held<unknown>();
  answer = () => say.promise;
  write('topic', 'Hallo');
  const sending = store.send('topic');
  write('topic', 'Und noch etwas');
  say.fail(offline());
  await sending;
  if (way === 'flow') flow([sent(said()[0]!)]);
  else {
    answer = async () => ({ entries: [sent(said()[0]!)], more: false });
    await store.load('topic');
  }

  expect(store.draft('topic').text).toBe('Und noch etwas');
  expect(texts('topic')).toEqual(['Hallo']);
});

test('page_that_holds_the_message_survives_the_late_failure', async () => {
  const say = held<unknown>();
  answer = async (name) =>
    name === 'chat.say' ? say.promise : { entries: [sent(said()[0]!)], more: false };
  write('topic', 'Hallo');
  const sending = store.send('topic');
  await store.load('topic');
  say.fail(offline());

  expect(await sending).toBe('topic');
  expect(texts('topic')).toEqual(['Hallo']);
  expect(store.draft('topic').text).toBe('');
});

test.for(['Hier', ''])('other_files_are_another_message with text "%s"', async (text) => {
  answer = refuse;
  store.attach('topic', [file('a.csv')]);
  await attached();
  write('topic', text);
  await store.send('topic');
  await store.send('topic');
  store.detach('topic', store.draft('topic').files[0]!.key);
  store.attach('topic', [file('b.csv')]);
  await attached();
  await store.send('topic');

  const [first, again, other] = said();
  expect(again!.id).toBe(first!.id);
  expect(other!.id).not.toBe(first!.id);
});

test('late_arrival_takes_only_what_was_sent', async () => {
  answer = refuse;
  write('topic', 'Hier');
  await store.send('topic');
  store.attach('topic', [file('b.csv')]);
  await attached();
  flow([sent(said()[0]!)]);

  expect(store.draft('topic').text).toBe('');
  expect(store.draft('topic').files.map((one) => one.name)).toEqual(['b.csv']);
});

test('a_changed_message_that_arrived_is_told', async () => {
  answer = refuse;
  write('topic', 'ja');
  await store.send('topic');
  write('topic', 'jawohl');
  flow([sent(said()[0]!)]);

  expect(store.draft('topic').text).toBe('jawohl');
  expect(store.draft('topic').problem).toBe('Die erste Fassung ist angekommen.');
});

test('the_same_words_twice_on_the_way_are_two_messages', async () => {
  const say = held<unknown>();
  answer = () => say.promise;
  write('topic', 'ja');
  void store.send('topic');
  write('topic', 'ja');
  void store.send('topic');

  expect(said()[1]!.id).not.toBe(said()[0]!.id);
});

test('two_that_fail_stay_in_their_order', async () => {
  const one = held<unknown>();
  const two = held<unknown>();
  const waiting = [one, two];
  answer = () => waiting.shift()!.promise;
  write('topic', 'Eins');
  const first = store.send('topic');
  write('topic', 'Zwei');
  const second = store.send('topic');
  one.fail(offline());
  await first;
  two.fail(offline());
  await second;

  expect(store.draft('topic').text).toBe('Eins\nZwei');
});

test('a_file_that_did_not_upload_holds_the_message_back', async () => {
  let fails = true;
  store = new ChatStore(
    { call: (async () => calls.push(['chat.say', {}])) as never, onFlow: () => () => {} },
    async () => {
      if (fails) throw offline();
      return 'id';
    },
  );
  store.attach('topic', [file('a.csv')]);
  await attached();
  write('topic', 'Hier die Liste');
  await store.send('topic');

  expect(calls).toEqual([]);
  expect(store.draft('topic').problem).toBe(
    'Eine Datei fehlt noch. Lade sie noch einmal hoch oder entferne sie.',
  );
  fails = false;
  store.draft('topic').files[0]!.retry!();
  await attached();
  expect(store.draft('topic').files[0]).toMatchObject({ id: 'id', problem: undefined });
  expect(store.draft('topic').problem).toBeUndefined();
});

test('older_page_for_an_old_place_is_thrown_away', async () => {
  const pages: Record<string, unknown> = {
    newest: lines(100, 149, true),
    e100: lines(50, 99, true),
  };
  answer = async (_name, request: never) =>
    pages[(request as { before: string | null }).before ?? 'newest'];
  await store.load('topic');
  await store.loadOlder('topic');
  const older = held<unknown>();
  pages.e50 = older.promise;
  const late = store.loadOlder('topic');
  Object.assign(pages, {
    newest: lines(120, 169, true),
    e120: lines(70, 119, true),
    e70: lines(20, 69, true),
  });
  await store.load('topic');
  older.give(lines(1, 49, false));
  await late;

  expect(texts('topic')[0]).toBe('e20');
  expect(store.more('topic')).toBe(true);
});

test('a_fresh_load_goes_down_to_the_oldest_shown', async () => {
  answer = async (_name, request: never) =>
    (request as { before: string | null }).before === null
      ? lines(51, 100, true)
      : lines(1, 50, false);
  await store.load('topic');
  await store.loadOlder('topic');
  await store.load('topic');

  expect(texts('topic')).toHaveLength(100);
  expect(store.more('topic')).toBe(false);
});

// kept by the code already, nothing caught a break
test('a_failing_answer_keeps_what_the_flow_brought', async () => {
  const say = held<unknown>();
  answer = () => say.promise;
  write('topic', 'Hallo');
  const sending = store.send('topic');
  flow([sent(said()[0]!)]);
  say.fail(offline());

  expect(await sending).toBe('topic');
  expect(texts('topic')).toEqual(['Hallo']);
  expect(store.draft('topic').text).toBe('');
});

test('an_old_page_does_not_overwrite_newer_entries', async () => {
  flow([entry('a')]);
  const page = held<unknown>();
  answer = () => page.promise;
  const loading = store.load('topic');
  flow([entry('a', { text: 'newer' })]);
  page.give({ entries: [entry('a')], more: false });
  await loading;

  expect(texts('topic')).toEqual(['newer']);
});

test('a_reload_keeps_what_is_being_sent', async () => {
  answer = async (name) =>
    name === 'chat.say' ? new Promise(() => {}) : { entries: [], more: false };
  write('topic', 'Hallo');
  void store.send('topic');
  await store.load('topic');

  expect(texts('topic')).toEqual(['Hallo']);
});

test('nothing_goes_while_a_file_uploads', async () => {
  store.attach('topic', [file('a.csv')]);
  write('topic', 'Hier');
  await store.send('topic');

  expect(said()).toEqual([]);
});

test('chosen_projects_are_sent', async () => {
  write(newChat, 'Hallo');
  store.draft(newChat).projects = ['shop'];
  await store.send(newChat);

  expect(said()[0]!.projectIds).toEqual(['shop']);
});

afterEach(() => {
  vi.unstubAllGlobals();
});

// a request that answers what the test says
function hostAnswers(status: number, response: unknown = null) {
  const opened: string[] = [];
  class Request {
    status = status;
    response = response;
    upload = {};
    onload = () => {};
    open = (method: string, address: string) => opened.push(`${method} ${address}`);
    setRequestHeader() {}
    send = () => queueMicrotask(() => this.onload());
  }
  vi.stubGlobal('XMLHttpRequest', Request);
  vi.stubGlobal('sessionStorage', { getItem: () => 'secret' });
  return opened;
}
const put = (chat: string) => upload(chat, file('a.csv'), () => {}, new AbortController().signal);

test('a_file_goes_to_the_address_of_its_chat', async () => {
  const opened = hostAnswers(200, { id: 'f1' });

  expect(await put('topic')).toBe('f1');
  expect(await put(newChat)).toBe('f1');
  expect(opened).toEqual(['PUT /files/topic', 'PUT /files/new']);
});

test.for([
  [413, 'Zu groß. Eine Datei darf höchstens 50 MB haben.'],
  [503, 'Die Datenbank antwortet nicht.'],
] as const)('a_refused_upload_says_why %s', async ([status, text]) => {
  hostAnswers(status);

  await expect(put('topic')).rejects.toThrow(text);
});

test('an_older_page_that_fails_is_told_and_can_be_loaded_again', async () => {
  answer = async () => lines(50, 99, true);
  await store.load('topic');
  const page = held<unknown>();
  answer = () => page.promise;
  const loading = store.loadOlder('topic');
  expect(store.older('topic')).toBe('loading');
  page.fail(offline());
  await loading;
  expect(store.older('topic')).toBe('failed');
  expect(store.more('topic')).toBe(true);

  answer = async () => lines(1, 49, false);
  await store.loadOlder('topic');
  expect(store.older('topic')).toBeUndefined();
  expect(texts('topic')).toHaveLength(99);
});

test('a_failed_line_from_below_moves_into_the_new_topic', () => {
  store.draft(newChat).text = 'Schon da';
  store.adopt({ id: 'line', text: 'Von unten', problem: 'Nicht gesendet.' });

  expect(store.draft(newChat)).toMatchObject({
    text: 'Von unten\nSchon da',
    problem: 'Nicht gesendet.',
  });
});

test.for(['localhost', 'localhost:80/x', 'LocalHost/app'])(
  'a_link_that_shows_%s_shows_where_it_goes',
  (shown) => {
    expect(toHtml(`[${shown}](https://evil.example)`)).toContain('>https://evil.example</a>');
  },
);

test('a_reload_after_a_failed_one_still_goes_down_to_the_oldest_shown', async () => {
  const pages = async (_name: string, request: never) =>
    (request as { before: string | null }).before === null
      ? lines(51, 100, true)
      : lines(1, 50, false);
  answer = pages;
  await store.load('topic');
  await store.loadOlder('topic');
  answer = refuse;
  await store.load('topic');
  answer = pages;
  await store.load('topic');

  expect(texts('topic')).toHaveLength(100);
});

const maybe = 'Keine Antwort, vielleicht ist es schon angekommen.';
const refused = async () => {
  throw new CallProblem('refused', 'So nicht.');
};

test('the_warning_stays_while_it_is_true_for_a_part', async () => {
  answer = refuse;
  write('topic', 'Eins');
  await store.send('topic');
  write('topic', 'Eins\nZwei');
  answer = refused;
  await store.send('topic');

  expect(store.draft('topic').problem).toBe(maybe);
});

test('words_written_again_after_emptying_the_field_are_a_new_message', async () => {
  answer = refuse;
  write(newChat, 'Idee');
  await store.send(newChat);
  write(newChat, '');
  write(newChat, 'Idee');
  await store.send(newChat);

  expect(said()[1]!.id).not.toBe(said()[0]!.id);
});

test('a_failure_keeps_what_was_chosen_since', async () => {
  const say = held<unknown>();
  answer = () => say.promise;
  write(newChat, 'Erstes');
  const sending = store.send(newChat);
  write(newChat, 'Zweites');
  store.draft(newChat).projects = ['shop'];
  store.draft(newChat).planFirst = true;
  say.fail(offline());
  await sending;

  expect(store.draft(newChat)).toMatchObject({ projects: ['shop'], planFirst: true });
});

test.for(['failed', 'database'] as const)('a_%s_call_is_not_called_unsent', async (code) => {
  answer = async () => {
    throw new CallProblem(code);
  };
  write('topic', 'Hallo');
  await store.send('topic');

  expect(store.draft('topic').problem).toBe(maybe);
});

// a store whose line below is under the hand of the test
function withBox() {
  const source = {
    call: (async (name: string, request: never) => {
      calls.push([name, request]);
      return answer(name, request);
    }) as never,
    onFlow: ((_name: string, handler: (items: readonly ChatEntry[]) => void) => {
      const before = flow;
      flow = (items) => {
        before(items);
        handler(items);
      };
      return () => {};
    }) as never,
  };
  flow = () => {};
  const box = new Outbox(source);
  const mine = new ChatStore(source, async (_chat, one) => `id-${one.name}`, box);
  return { box, mine, line: new Line(box), talk: new Talk(mine, box) };
}

test.for(['projects', 'planFirst'] as const)('other_%s_are_another_message', async (chosen) => {
  answer = refuse;
  write(newChat, 'Idee');
  await store.send(newChat);
  if (chosen === 'projects') store.draft(newChat).projects = ['shop'];
  else store.draft(newChat).planFirst = true;
  await store.send(newChat);

  expect(said()[1]!.id).not.toBe(said()[0]!.id);
});

test('words_that_landed_are_a_new_message_when_written_again', async () => {
  answer = refuse;
  write('topic', 'ja');
  await store.send('topic');
  flow([sent(said()[0]!)]);
  write('topic', 'ja');
  await store.send('topic');

  expect(said()[1]!.id).not.toBe(said()[0]!.id);
});

test('a_text_taken_over_from_the_line_leaves_once_it_is_there', async () => {
  const { box, mine, line } = withBox();
  answer = refuse;
  line.text = 'Von unten';
  await line.send(() => true);
  mine.adopt(box.stranded!);
  flow([sent(said()[0]!)]);

  expect(mine.draft(newChat)).toMatchObject({ text: '', problem: undefined });
});

test.for([
  ['', ''],
  ['bitte', 'bitte'],
])('a_late_arrival_leaves_the_line with "%s" typed on', async ([typed, rest]) => {
  const { line } = withBox();
  const say = held<unknown>();
  answer = () => say.promise;
  line.text = 'Hallo';
  const sending = line.send(() => false);
  line.text = typed!;
  say.fail(offline());
  await sending;
  flow([sent(said()[0]!)]);

  expect(line).toMatchObject({ text: rest, problem: undefined });
});

test('the_field_sends_no_topic_while_the_line_makes_one', async () => {
  const { mine, line } = withBox();
  answer = () => new Promise(() => {});
  line.text = 'Von unten';
  void line.send(() => true);
  mine.draft(newChat).text = 'Noch eins';
  void mine.send(newChat);

  expect(said()).toHaveLength(1);
});

test('the_answer_of_the_line_takes_no_draft_along_that_was_there', () => {
  const { mine, talk } = withBox();
  mine.draft(newChat).text = 'Schon da';
  talk.follow({ chatId: null });
  talk.follow({ chatId: 'born' });

  expect(talk.selected).toBeNull();
  expect(mine.draft(newChat).text).toBe('Schon da');
});

test('files_go_along_into_the_born_topic', async () => {
  store.attach(newChat, [file('a.csv')]);
  await attached();
  store.move(newChat, 'born');

  expect(store.draft('born').files.map((one) => one.name)).toEqual(['a.csv']);
  expect(store.draft(newChat).files).toEqual([]);
});

test('a_page_does_not_remove_an_entry_that_changed_meanwhile', async () => {
  flow([entry('a')]);
  const page = held<unknown>();
  answer = () => page.promise;
  const loading = store.load('topic');
  flow([entry('a', { text: 'newer' })]);
  page.give({ entries: [], more: false });
  await loading;

  expect(texts('topic')).toEqual(['newer']);
});

test('the_answer_does_not_overwrite_the_newer_entry_of_the_flow', async () => {
  const say = held<unknown>();
  answer = () => say.promise;
  write('topic', 'Hallo');
  const sending = store.send('topic');
  const own = sent(said()[0]!);
  flow([{ ...own, read: true }]);
  say.give({ chatId: 'topic', entry: own });
  await sending;

  expect(store.entries('topic')[0]!.read).toBe(true);
});
