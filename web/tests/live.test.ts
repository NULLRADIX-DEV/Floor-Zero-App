import { HubConnectionState, type IStreamSubscriber } from '@microsoft/signalr';
import { SvelteMap } from 'svelte/reactivity';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { CallProblem } from '../src/api/call';
import { Live } from '../src/api/live.svelte';
import { buildHub, hostSource } from '../src/api/source';
import type { LiveBatch, LiveChange } from '../src/api/types.gen';
import { ScriptedSource } from './support/scriptedSource';
import { stubFetch, stubStorage } from './support/browserGlobals';

let source: ScriptedSource;
let live: Live;

beforeEach(() => {
  vi.useFakeTimers();
  source = new ScriptedSource();
  live = new Live();
  live.start(source);
});

afterEach(() => {
  live.stop();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const batch = (
  seq: number,
  changes: LiveChange[] = [],
  fresh = false,
  epoch = 'first',
): LiveBatch => ({ epoch, seq, fresh, changes });
const orders = (items: { id: string; title: string }[], removed: string[] = []): LiveChange => ({
  name: 'orders',
  items,
  removed,
});
const titles = () => [...live.section('orders').values()].map((order) => order.title);

const first = (seq = 1) => source.last.batch(batch(seq, [], true));
const again = (seq: number) => source.last.batch(batch(seq));

test('tests_run_on_the_browser_build', () => {
  expect(SvelteMap).not.toBe(Map);
  // a $state field has a getter only in the client build
  expect(Object.getOwnPropertyDescriptor(Live.prototype, 'status')?.get).toBeDefined();
});

test('continues_with_the_last_number', () => {
  expect(source.last).toMatchObject({ epoch: null, after: 0 });
  first(7);
  source.last.batch(batch(8, [orders([])]));
  source.last.end('lost');
  vi.advanceTimersByTime(0);

  expect(source.follows).toHaveLength(2);
  expect(source.last).toMatchObject({ epoch: 'first', after: 8 });
});

test.each([
  ['another run', 3, 'second'],
  ['a higher number', 5, 'first'],
  ['a lower number', 2, 'first'],
])('empty_batch_with_%s_is_not_believed', (_, seq, epoch) => {
  first(3);
  source.last.end('lost');
  vi.advanceTimersByTime(0);

  source.last.batch(batch(seq, [], false, epoch));

  expect(live.status).toBe('lost');
  vi.advanceTimersByTime(15_000);
  expect(source.last).toMatchObject({ epoch: null, after: 0 });
});

test('fresh_start_clears_everything', () => {
  source.last.batch(batch(9, [orders([{ id: 'a', title: 'old' }])], true));
  const held = live.section('orders');

  source.last.batch(batch(1, [orders([{ id: 'b', title: 'new' }])], true, 'second'));

  expect(titles()).toEqual(['new']);
  expect(live.section('orders')).toBe(held);
  expect(live.fresh).toBe(2);
  source.last.end('lost');
  vi.advanceTimersByTime(0);
  expect(source.last).toMatchObject({ epoch: 'second', after: 1 });
});

test('empty_section_is_loaded_once_the_host_has_sent_it', () => {
  first();
  expect(live.isLoaded('orders')).toBe(false);

  source.last.batch(batch(2, [orders([])]));

  expect(live.isLoaded('orders')).toBe(true);
  expect(live.isLoaded('questions')).toBe(false);
  expect(titles()).toEqual([]);
});

test('new_epoch_forgets_what_was_loaded', () => {
  source.last.batch(batch(1, [orders([])], true));
  expect(live.isLoaded('orders')).toBe(true);

  source.last.batch(batch(0, [], true, 'second'));

  expect(live.isLoaded('orders')).toBe(false);
});

test('short_break_keeps_what_was_loaded', () => {
  source.last.batch(batch(1, [orders([])], true));

  source.last.end('lost');
  expect(live.isLoaded('orders')).toBe(true);
  vi.advanceTimersByTime(0);
  again(1);

  expect(live.isLoaded('orders')).toBe(true);
});

test('without_the_database_only_what_was_read_is_loaded', () => {
  first(0);
  source.last.batch(
    batch(1, [{ name: 'host', items: [{ id: 'host', phase: 'noDatabase' }], removed: [] }]),
  );

  expect(live.status).toBe('live');
  expect(live.isLoaded('host')).toBe(true);
  expect(live.isLoaded('questions')).toBe(false);
});

test('section_that_is_taken_back_shows_nothing_until_it_returns', () => {
  source.last.batch(batch(1, [orders([{ id: 'a', title: 'old' }])], true));

  source.last.batch(batch(2, [{ name: 'orders', items: [], removed: null }]));
  expect(live.isLoaded('orders')).toBe(false);
  expect(titles()).toEqual([]);

  source.last.batch(batch(3, [orders([{ id: 'a', title: 'new' }])]));
  expect(live.isLoaded('orders')).toBe(true);
  expect(titles()).toEqual(['new']);
});

test('same_entry_twice_stands_once', () => {
  const lines: unknown[] = [];
  live.onFlow('log', (items) => lines.push(...items));
  const step = batch(2, [
    orders([{ id: 'a', title: 'one' }]),
    { name: 'log', items: [{ id: 1 }], removed: [] },
  ]);

  first();
  source.last.batch(step);
  source.last.batch(step);

  expect(titles()).toEqual(['one']);
  expect(lines).toHaveLength(1);
});

test('changed_entry_replaces_the_old_one', () => {
  const two = [
    { id: 'a', title: 'one' },
    { id: 'b', title: 'two' },
  ];
  source.last.batch(batch(1, [orders(two)], true));
  source.last.batch(batch(2, [orders([{ id: 'a', title: 'changed' }], ['b'])]));

  expect(titles()).toEqual(['changed']);
});

test('number_is_the_key_of_an_entry', () => {
  source.last.batch(batch(1, [{ name: 'host', items: [{ id: 5 }], removed: [] }], true));

  expect([...live.section('host').keys()]).toEqual(['5']);
});

test('left_flow_handler_is_not_called', () => {
  const handler = vi.fn();
  live.onFlow('chat', handler)();
  first();
  source.last.batch(batch(2, [{ name: 'chat', items: [{ id: 'x' }], removed: [] }]));

  expect(handler).not.toHaveBeenCalled();
});

test('a_throwing_handler_costs_nothing_else', () => {
  const reported = vi.fn();
  vi.stubGlobal('reportError', reported);
  const failure = new Error('view');
  const other = vi.fn();
  live.onFlow('chat', () => {
    throw failure;
  });
  live.onFlow('chat', other);

  const chat = { name: 'chat', items: [{ id: 'x' }], removed: [] };
  source.last.batch(batch(1, [chat, orders([{ id: 'a', title: 'decided' }])], true));

  expect(titles()).toEqual(['decided']);
  expect(live.fresh).toBe(1);
  expect(other).toHaveBeenCalled();
  expect(reported).toHaveBeenCalledWith(failure);
  expect(live.problem).toEqual(expect.any(String));
});

test('problem_goes_with_a_fresh_start', () => {
  vi.stubGlobal('reportError', vi.fn());
  live.onFlow('chat', () => {
    throw new Error('view');
  });
  source.last.batch(batch(1, [{ name: 'chat', items: [{ id: 'x' }], removed: [] }], true));
  expect(live.problem).not.toBeNull();

  first(2);

  expect(live.problem).toBeNull();
});

test('a_host_that_stays_away_is_gone', () => {
  first();
  source.last.end('lost');
  vi.advanceTimersByTime(29_000);
  expect([live.lostFor, live.goneFor]).toEqual([true, false]);
  source.last.end('lost');
  vi.advanceTimersByTime(1000);
  expect(live.goneFor).toBe(true);

  again(1);

  expect([live.lostFor, live.goneFor]).toEqual([false, false]);
});

test.each([
  ['a_gap', batch(3, [orders([{ id: 'b', title: 'two' }])])],
  ['a_foreign_epoch', batch(2, [orders([{ id: 'b', title: 'two' }])], false, 'other')],
  ['an_empty_batch_of_another_run', batch(1, [], false, 'other')],
  ['an_empty_batch_with_a_new_number', batch(2)],
])('%s_asks_for_everything_again', (_name, strange) => {
  source.last.batch(batch(1, [orders([{ id: 'a', title: 'one' }])], true));
  const old = source.last;

  old.batch(strange);

  expect(titles()).toEqual(['one']);
  expect(old.stopped).toBe(true);
  expect(live.status).toBe('lost');
  vi.advanceTimersByTime(1000);
  expect(source.last).toMatchObject({ epoch: null, after: 0 });
});

test('only_a_batch_makes_it_live', () => {
  expect(live.status).toBe('connecting');
  first(4);
  expect(live.status).toBe('live');
  source.last.end('lost');
  vi.advanceTimersByTime(0);
  expect(live.status).toBe('lost');

  again(4);

  expect(live.status).toBe('live');
});

function pausesOf(count: number, end: 'lost' | 'ended' = 'lost'): number[] {
  return Array.from({ length: count }, () => {
    const before = source.follows.length;
    source.last.end(end);
    vi.advanceTimersByTime(0);
    let waited = 0;
    for (; source.follows.length === before && waited < 20_000; waited += 100)
      vi.advanceTimersByTime(100);
    return waited;
  });
}

test('tries_again_without_end', () => {
  vi.spyOn(Math, 'random').mockReturnValue(0);

  expect(pausesOf(8)).toEqual([0, 1000, 2000, 4000, 8000, 15_000, 15_000, 15_000]);
  expect(pausesOf(100).every((pause) => pause === 15_000)).toBe(true);
});

test('pause_has_a_little_chance_in_it', () => {
  vi.spyOn(Math, 'random').mockReturnValue(0.5);

  expect(pausesOf(6)).toEqual([0, 900, 1800, 3600, 7200, 13_500]);
});

test('pause_starts_anew_after_ten_seconds_live', () => {
  vi.spyOn(Math, 'random').mockReturnValue(0);
  pausesOf(4);
  first();
  vi.advanceTimersByTime(5000);
  again(1);
  vi.advanceTimersByTime(5000);

  expect(pausesOf(2)).toEqual([0, 1000]);
});

test('a_shorter_live_time_keeps_the_pause_growing', () => {
  vi.spyOn(Math, 'random').mockReturnValue(0);
  pausesOf(4);
  first();
  vi.advanceTimersByTime(9999);

  expect(pausesOf(1)).toEqual([8000]);
  vi.advanceTimersByTime(60_000);
  expect(pausesOf(1)).toEqual([15_000]);
});

test('ended_stream_waits_at_least_a_second', () => {
  vi.spyOn(Math, 'random').mockReturnValue(0);
  first();

  expect(pausesOf(4, 'ended')).toEqual([1000, 1000, 2000, 4000]);
  expect(live.status).toBe('lost');
});

test('short_break_is_not_shown', () => {
  first();
  vi.advanceTimersByTime(60_000);

  source.last.end('lost');
  vi.advanceTimersByTime(1999);
  expect([live.status, live.lostFor]).toEqual(['lost', false]);
  vi.advanceTimersByTime(1);
  expect(live.lostFor).toBe(true);

  again(1);
  expect([live.status, live.lostFor]).toEqual(['live', false]);
});

test('a_later_break_waits_two_seconds_again', () => {
  first();
  source.last.end('lost');
  vi.advanceTimersByTime(1500);
  again(1);
  source.last.end('lost');
  vi.advanceTimersByTime(1999);

  expect(live.lostFor).toBe(false);
});

test('retries_without_a_batch_do_not_restart_the_two_seconds', () => {
  vi.spyOn(Math, 'random').mockReturnValue(0);
  first();

  pausesOf(3);

  expect(live.lostFor).toBe(true);
});

test('a_start_without_an_answer_is_shown_after_two_seconds', () => {
  vi.advanceTimersByTime(2000);

  expect([live.status, live.lostFor]).toEqual(['connecting', true]);
});

test('old_stream_has_no_say', () => {
  first();
  const old = source.last;
  old.end('lost');
  vi.advanceTimersByTime(0);

  old.batch(batch(2, [orders([{ id: 'late', title: 'late' }])]));
  old.end('closed');

  expect(titles()).toEqual([]);
  expect(live.status).toBe('lost');
  expect(source.follows).toHaveLength(2);
});

test('nothing_is_tried_after_stop', () => {
  source.last.end('lost');
  live.stop();
  vi.advanceTimersByTime(60_000);

  expect(source.follows).toHaveLength(1);
});

test('old_secret_ends_the_window', () => {
  first();
  source.last.end('closed');
  vi.advanceTimersByTime(60_000);

  expect(live.status).toBe('closed');
  expect(source.follows).toHaveLength(1);
});

test('a_new_start_is_not_closed_any_more', () => {
  live.close();

  live.start(source);

  expect(live.status).toBe('connecting');
});

test('refused_call_ends_the_window', async () => {
  source.answer = () => Promise.reject(new CallProblem('closed'));
  first();

  await expect(live.call('alarm.raise', {})).rejects.toThrow(CallProblem);

  expect(live.status).toBe('closed');
  expect(source.last.stopped).toBe(true);
});

function fakeHub(start: () => Promise<void> = async () => {}) {
  let subscriber!: IStreamSubscriber<LiveBatch>;
  const followed: unknown[][] = [];
  const hub = {
    state: HubConnectionState.Disconnected,
    followed,
    disposed: vi.fn(),
    starts: 0,
    start: async () => {
      hub.starts++;
      await start();
      hub.state = HubConnectionState.Connected;
    },
    stream: <T>(...args: unknown[]) => {
      followed.push(args);
      return {
        subscribe: (given: IStreamSubscriber<T>) => {
          subscriber = given as IStreamSubscriber<LiveBatch>;
          return { dispose: hub.disposed };
        },
      };
    },
    subscriber: () => subscriber,
  };
  return hub;
}

function answering(answer: () => unknown = () => stubFetch(501)) {
  stubStorage({ 'floorzero.secret': 's3cret' });
  answer();
}

async function following() {
  answering();
  const hub = fakeHub();
  const onBatch = vi.fn();
  const onEnd = vi.fn();
  const stop = hostSource(hub).follow('first', 7, onBatch, onEnd);
  await vi.waitFor(() => expect(hub.followed).toHaveLength(1));
  return { hub, onBatch, onEnd, stop };
}

test('source_follows_with_epoch_and_number', async () => {
  const { hub } = await following();

  expect(hub.followed).toEqual([['Follow', 'first', 7]]);
});

test('source_hands_on_every_batch', async () => {
  const { hub, onBatch } = await following();

  hub.subscriber().next(batch(8));

  expect(onBatch).toHaveBeenCalledWith(batch(8));
});

test('source_cancels_the_stream_on_stop', async () => {
  const { hub, stop } = await following();

  stop();

  expect(hub.disposed).toHaveBeenCalled();
});

test.each([
  [HubConnectionState.Connected, 'ended'],
  [HubConnectionState.Disconnected, 'lost'],
])('stream_that_fails_while_%s_is_%s', async (state, expected) => {
  const { hub, onEnd } = await following();

  hub.subscriber().error(new Error('gone'));
  hub.state = state;

  await vi.waitFor(() => expect(onEnd).toHaveBeenCalledWith(expected));
});

test('completed_stream_is_ended', async () => {
  const { hub, onEnd } = await following();

  hub.subscriber().complete();

  await vi.waitFor(() => expect(onEnd).toHaveBeenCalledWith('ended'));
});

test('stop_during_the_connect_follows_nothing', async () => {
  answering();
  let finish!: () => void;
  const hub = fakeHub(() => new Promise((resolve) => (finish = resolve)));

  const stop = hostSource(hub).follow(null, 0, vi.fn(), vi.fn());
  await vi.waitFor(() => expect(hub.starts).toBe(1));
  stop();
  finish();
  await vi.advanceTimersByTimeAsync(0);

  expect(hub.followed).toEqual([]);
});

test.each<[string, () => unknown, string]>([
  ['a_refused_secret', () => stubFetch(401), 'closed'],
  [
    'an_unreachable_host',
    () => vi.stubGlobal('fetch', () => Promise.reject(new TypeError('network'))),
    'lost',
  ],
  ['a_proxy_without_host', () => stubFetch(502), 'lost'],
  ['a_proxy_error', () => stubFetch(500), 'lost'],
])('%s_opens_no_socket', async (_name, answer, expected) => {
  answering(answer);
  const hub = fakeHub();
  const onEnd = vi.fn();

  hostSource(hub).follow(null, 0, vi.fn(), onEnd);

  await vi.waitFor(() => expect(onEnd).toHaveBeenCalledWith(expected));
  expect(hub.starts).toBe(0);
});

test('without_a_secret_the_window_is_closed_and_nothing_is_asked', async () => {
  stubStorage();
  const fetched = stubFetch(200);
  const onEnd = vi.fn();

  hostSource(fakeHub()).follow(null, 0, vi.fn(), onEnd);

  await vi.waitFor(() => expect(onEnd).toHaveBeenCalledWith('closed'));
  expect(fetched).not.toHaveBeenCalled();
});

test('question_about_the_secret_has_a_time_limit', async () => {
  stubStorage({ 'floorzero.secret': 's3cret' });
  const fetched = stubFetch(501);

  hostSource(fakeHub()).follow(null, 0, vi.fn(), vi.fn());

  await vi.waitFor(() => expect(fetched).toHaveBeenCalled());
  expect(fetched.mock.calls[0]![1].signal).toBeInstanceOf(AbortSignal);
});

test('socket_that_does_not_open_is_lost', async () => {
  answering();
  const onEnd = vi.fn();

  hostSource(fakeHub(() => Promise.reject(new Error('no socket')))).follow(null, 0, vi.fn(), onEnd);

  await vi.waitFor(() => expect(onEnd).toHaveBeenCalledWith('lost'));
});

test('secret_never_reaches_the_console', async () => {
  const secret = 's3cret-in-no-log';
  stubStorage({ 'floorzero.secret': secret });
  stubFetch(501);
  const methods = ['log', 'info', 'warn', 'error', 'debug', 'trace'] as const;
  const spies = methods.map((method) => vi.spyOn(console, method).mockImplementation(() => {}));
  const address = `ws://127.0.0.1:1/live?access_token=${secret}`;

  const failing = fakeHub(() => Promise.reject(new Error(address)));
  const ended = vi.fn();
  hostSource(failing).follow(null, 0, vi.fn(), ended);
  await vi.waitFor(() => expect(ended).toHaveBeenCalled());

  // the real builder with a socket that connects, so its own log level is tested
  const sent: string[] = [];
  class FakeSocket {
    static OPEN = 1;
    readyState = 1;
    onopen?: () => void;
    onmessage?: (message: { data: string }) => void;
    onclose?: (event: { wasClean: boolean; code: number }) => void;
    constructor(url: string, _protocols: unknown, options: unknown) {
      sent.push(url + JSON.stringify(options));
      queueMicrotask(() => this.onopen?.());
    }
    send(data: string) {
      if (!data.includes('protocol')) return;
      queueMicrotask(() => this.onmessage?.({ data: '{}\u001e' }));
    }
    close() {
      this.onclose?.({ wasClean: true, code: 1000 });
    }
  }
  const real = buildHub('http://127.0.0.1:1/live', { WebSocket: FakeSocket } as object);
  await real.start();
  await real.stop();

  expect(sent.join()).toContain(secret);
  expect(spies.flatMap((spy) => spy.mock.calls)).toEqual([]);
});

test('a_break_before_the_source_counts_on', () => {
  live.stop();
  live.waiting();
  vi.advanceTimersByTime(1500);
  live.start(source);
  vi.advanceTimersByTime(500);

  expect(live.lostFor).toBe(true);
});
