import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { call, CallProblem, type CallCode } from '../src/api/call';
import { stubFetch, stubStorage } from './support/browserGlobals';

beforeEach(() => stubStorage({ 'floorzero.secret': 's3cret' }));
afterEach(() => vi.unstubAllGlobals());

const problem = () =>
  call('alarm.raise', {}).then(
    () => expect.fail('no problem'),
    (error: CallProblem) => error,
  );

test('call_carries_the_secret', async () => {
  const fetched = stubFetch(200, { items: [] });

  expect(await call('approvals.standing', {})).toEqual({ items: [] });

  const [url, init] = fetched.mock.calls[0]!;
  expect(url).toBe('/api/approvals.standing');
  expect(init.method).toBe('POST');
  expect(new Headers(init.headers).get('Authorization')).toBe('Bearer s3cret');
});

test('problem_keeps_the_text_of_the_host', async () => {
  stubFetch(400, { code: 'refused', message: 'Das Projekt pausiert.' });

  const error = await problem();

  expect(error).toBeInstanceOf(CallProblem);
  expect(error.code).toBe('refused');
  expect(error.message).toBe('Das Projekt pausiert.');
});

test.each<[number, string, CallCode]>([
  [400, 'failed', 'failed'],
  [503, 'database', 'database'],
  [501, 'missing', 'missing'],
  [500, 'failed', 'failed'],
  [401, 'refused', 'closed'],
])('status_%i_with_%s_shows_a_fixed_text', async (status, code, expected) => {
  stubFetch(status, { code, message: 'text of the host' });

  const error = await problem();

  expect(error.code).toBe(expected);
  expect(error.message).not.toBe('text of the host');
  expect(error.message).not.toBe('');
});

test('unreachable_host_is_offline_and_not_asked_again', async () => {
  const fetched = vi.fn(async () => Promise.reject(new TypeError('network')));
  vi.stubGlobal('fetch', fetched);

  expect((await problem()).code).toBe('offline');
  expect(fetched).toHaveBeenCalledTimes(1);
});

function stubTimeLimit() {
  const limit = new AbortController();
  const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limit.signal);
  return { timeout, pass: () => limit.abort(new DOMException('late', 'TimeoutError')) };
}

const untilAborted = (signal: AbortSignal) =>
  new Promise<never>((_resolve, reject) =>
    signal.addEventListener('abort', () => reject(signal.reason)),
  );

test.each<[string, (signal: AbortSignal) => Promise<unknown>]>([
  ['without_an_answer', untilAborted],
  [
    'with_half_an_answer',
    async (signal) => ({ ok: true, status: 200, json: () => untilAborted(signal) }),
  ],
])('call_%s_ends_after_a_minute_and_is_not_repeated', async (_name, answer) => {
  const limit = stubTimeLimit();
  const fetched = vi.fn((_url: string, init: RequestInit) => answer(init.signal!));
  vi.stubGlobal('fetch', fetched);

  const pending = problem();
  await new Promise((resolve) => setTimeout(resolve));
  limit.pass();
  const error = await pending;

  expect(limit.timeout).toHaveBeenCalledWith(60_000);
  expect(error.code).toBe('offline');
  expect(error.message).toContain('nicht bekannt, ob es angekommen ist');
  expect(fetched).toHaveBeenCalledTimes(1);
  limit.timeout.mockRestore();
});

test('without_a_secret_nothing_is_asked', async () => {
  stubStorage();
  const fetched = stubFetch(200);

  expect((await problem()).code).toBe('closed');
  expect(fetched).not.toHaveBeenCalled();
});
