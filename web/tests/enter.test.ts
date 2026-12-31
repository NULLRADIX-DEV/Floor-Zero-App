import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { enter } from '../src/api/enter';
import { live } from '../src/api/live.svelte';
import { stubFetch, stubStorage } from './support/browserGlobals';

let steps: string[];

function stubAddress(hash: string) {
  vi.stubGlobal('location', { hash, pathname: '/', search: '' });
  vi.stubGlobal('history', {
    state: null,
    replaceState: (_state: unknown, _title: string, url: string) => steps.push(`address ${url}`),
  });
}

beforeEach(() => {
  steps = [];
});

afterEach(() => {
  live.close();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

test('ticket_leaves_the_address', async () => {
  stubAddress('#abc123');
  const stored = stubStorage();
  const fetched = vi.fn(async (url: string, init: RequestInit) => {
    steps.push(`ask ${url} ${init.body}`);
    return new Response(JSON.stringify({ secret: 's3cret' }));
  });
  vi.stubGlobal('fetch', fetched);

  expect(await enter()).toBe(true);

  expect(steps).toEqual(['address /', 'ask /enter {"ticket":"abc123"}']);
  expect([...stored.values()]).toEqual(['s3cret']);
});

test('a_reload_uses_the_kept_secret', async () => {
  stubAddress('');
  stubStorage({ 'floorzero.secret': 's3cret' });
  const fetched = stubFetch(200);

  expect(await enter()).toBe(true);
  expect(fetched).not.toHaveBeenCalled();
});

test('no_ticket_and_no_secret_is_closed', async () => {
  stubAddress('');
  stubStorage();

  expect(await enter()).toBe(false);
});

test('a_used_link_keeps_the_good_secret', async () => {
  stubAddress('#used');
  const stored = stubStorage({ 'floorzero.secret': 's3cret' });
  stubFetch(401);

  expect(await enter()).toBe(true);
  expect([...stored.values()]).toEqual(['s3cret']);
});

test('a_refused_ticket_without_a_secret_is_closed', async () => {
  stubAddress('#used');
  stubStorage();
  stubFetch(401);

  expect(await enter()).toBe(false);
});

const noAnswer = () => Promise.reject(new TypeError('network'));
const answer = () => new Response(JSON.stringify({ secret: 's3cret' }));

// enter() keeps asking, the test lets the clock run
async function later<T>(promise: Promise<T>, time = 60_000): Promise<T> {
  await vi.advanceTimersByTimeAsync(time);
  return promise;
}

test('every_try_has_its_own_time_limit', async () => {
  vi.useFakeTimers();
  stubAddress('#abc');
  stubStorage();
  const limit = vi.spyOn(AbortSignal, 'timeout').mockImplementation(() => AbortSignal.abort());
  const signals: unknown[] = [];
  vi.stubGlobal('fetch', async (_url: string, { signal }: RequestInit) => {
    signals.push(signal);
    if (signals.length < 3) throw signal!.reason;
    return answer();
  });

  expect(await later(enter())).toBe(true);
  expect(limit.mock.calls).toEqual([[5000], [5000], [5000]]);
  expect(new Set(signals).size).toBe(3);
});

test.each([
  ['#abc', {}],
  ['#abc', { 'floorzero.secret': 'old' }],
])('without_an_answer_it_waits_and_keeps_the_ticket %s %o', async (hash, kept) => {
  vi.useFakeTimers();
  stubAddress(hash);
  const stored = stubStorage(kept);
  const fetched = vi.fn(noAnswer as () => Promise<Response>);
  vi.stubGlobal('fetch', fetched);
  let done = false;

  const entered = enter().then((value) => ((done = true), value));
  await vi.advanceTimersByTimeAsync(120_000);

  expect(done).toBe(false);
  expect(live.status).toBe('lost');
  expect(stored.get('floorzero.ticket')).toBe('abc');
  // the pause grows to 15 s and stays there
  expect(fetched.mock.calls.length).toBeGreaterThan(8);
  expect(fetched.mock.calls.length).toBeLessThan(14);

  fetched.mockImplementation(async () => answer());
  expect(await later(entered)).toBe(true);
  expect([stored.get('floorzero.secret'), stored.has('floorzero.ticket')]).toEqual([
    's3cret',
    false,
  ]);
});

test('the_break_shows_2s_after_the_first_try', async () => {
  vi.useFakeTimers();
  stubAddress('#abc');
  stubStorage();
  const fetched = vi.fn(noAnswer as () => Promise<Response>);
  vi.stubGlobal('fetch', fetched);

  const entered = enter();
  await vi.advanceTimersByTimeAsync(1999);
  expect(live.lostFor).toBe(false);
  await vi.advanceTimersByTimeAsync(1);
  expect(live.lostFor).toBe(true);

  fetched.mockImplementation(async () => answer());
  await later(entered);
});

test('a_server_error_is_no_answer', async () => {
  vi.useFakeTimers();
  stubAddress('#abc');
  stubStorage();
  const fetched = stubFetch(200, { secret: 's3cret' });
  fetched.mockResolvedValueOnce(new Response('', { status: 502 }));

  expect(await later(enter())).toBe(true);
});

test('a_reload_asks_again_with_the_kept_ticket', async () => {
  stubAddress('');
  stubStorage({ 'floorzero.ticket': 'abc' });
  const fetched = stubFetch(200, { secret: 's3cret' });

  expect(await enter()).toBe(true);
  expect(fetched.mock.lastCall![1].body).toBe('{"ticket":"abc"}');
});

test('the_ticket_is_tried_once_more', async () => {
  stubAddress('#abc');
  stubStorage();
  const fetched = stubFetch(200, { secret: 's3cret' });
  fetched.mockRejectedValueOnce(new TypeError('network'));
  vi.useFakeTimers();

  expect(await later(enter())).toBe(true);
});

test.each([['{}'], ['not json']])('an_answer_without_secret_%s_is_closed', async (body) => {
  stubAddress('#abc');
  const stored = stubStorage();
  vi.stubGlobal('fetch', async () => new Response(body));

  expect(await enter()).toBe(false);
  expect(stored.size).toBe(0);
});
