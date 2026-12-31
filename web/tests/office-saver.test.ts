import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { SaveOfficeRequest } from '../src/api/types.gen';
import { OfficeSaver } from '../src/stage/officeSaver';

const stored: SaveOfficeRequest = { style: 'solid', messages: true, volume: 0.5 };

let save: ReturnType<typeof vi.fn<(request: SaveOfficeRequest) => Promise<unknown>>>;
let saver: OfficeSaver;

const later = (ms: number) => vi.advanceTimersByTimeAsync(ms);
const sent = () => save.mock.calls.map(([request]) => request);

beforeEach(() => {
  vi.useFakeTimers();
  save = vi.fn(async (_request: SaveOfficeRequest): Promise<unknown> => ({}));
  saver = new OfficeSaver(save, stored);
});

afterEach(() => {
  vi.useRealTimers();
});

test('first_change_goes_out_at_once', () => {
  saver.change({ style: 'dots' });

  expect(sent()).toEqual([{ ...stored, style: 'dots' }]);
});

test('many_changes_are_one_save_per_second', async () => {
  saver.change({ style: 'dots' });
  saver.change({ messages: false });
  saver.change({ volume: 0.8 });
  await later(999);
  expect(save).toHaveBeenCalledTimes(1);

  await later(1);
  expect(sent()[1]).toEqual({ style: 'dots', messages: false, volume: 0.8 });
  saver.change({ volume: 0.2 });
  await later(999);
  expect(save).toHaveBeenCalledTimes(2);
  await later(1);
  expect(save).toHaveBeenCalledTimes(3);
});

test('a_change_after_a_quiet_second_goes_out_at_once', async () => {
  saver.change({ style: 'dots' });
  await later(1000);

  saver.change({ style: 'solid' });
  expect(save).toHaveBeenCalledTimes(2);
});

test('restore_saves_nothing', async () => {
  saver.change(stored);
  await later(5000);

  expect(save).not.toHaveBeenCalled();
});

test('what_has_arrived_is_not_sent_again', async () => {
  saver.change({ style: 'dots' });
  saver.change({ messages: false });
  saver.change({ messages: true });
  await later(5000);

  expect(save).toHaveBeenCalledTimes(1);
});

test('failure_waits_for_the_next_change', async () => {
  save.mockRejectedValueOnce(new Error('offline'));
  saver.change({ style: 'dots' });
  await later(5000);
  expect(save).toHaveBeenCalledTimes(1);

  saver.change({ style: 'dots' });
  expect(sent()[1]).toEqual({ ...stored, style: 'dots' });
});

test('a_change_during_a_failing_save_still_goes_out', async () => {
  let fail = (_error: Error) => {};
  save.mockReturnValueOnce(new Promise((_, reject) => (fail = reject)));
  saver.change({ style: 'dots' });
  saver.change({ messages: false });
  fail(new Error('offline'));
  await later(1000);

  expect(sent()[1]).toEqual({ style: 'dots', messages: false, volume: 0.5 });
});

test('never_two_calls_at_once', async () => {
  let arrive = () => {};
  save.mockReturnValueOnce(new Promise<void>((resolve) => (arrive = resolve)));
  saver.change({ style: 'dots' });
  saver.change({ style: 'solid' });
  await later(5000);
  expect(save).toHaveBeenCalledTimes(1);

  arrive();
  await later(0);
  expect(sent()[1]).toEqual(stored);
});

test('closed_saver_is_silent', async () => {
  saver.change({ style: 'dots' });
  saver.change({ messages: false });
  saver.close();
  saver.change({ volume: 1 });

  expect(vi.getTimerCount()).toBe(0);
  await later(5000);
  expect(save).toHaveBeenCalledTimes(1);
});
