import { expect, test, vi } from 'vitest';
import { live } from '../src/api/live.svelte';
import { action, loaded } from '../src/parts/calls.svelte';
import { late, succeeded, tellLate } from '../src/parts/late';
import { forgetLate } from './support/late';
import { held } from './support/held';

test('an_action_runs_once_at_a_time', async () => {
  const answer = held<void>();
  const work = vi.fn(() => answer.promise);
  const call = action();

  const first = call.run(work);
  const second = call.run(work);
  answer.give();

  expect(await second).toBe(false);
  expect(await first).toBe(true);
  expect(work).toHaveBeenCalledOnce();
});

test('an_older_answer_does_not_win', async () => {
  const answers = [held<string>(), held<string>()];
  let asked = 0;
  const detail = loaded(() => answers[asked++]!.promise);
  const reads = [detail.read(), detail.read()];

  answers[1]!.give('neu');
  answers[0]!.give('alt');
  await Promise.all(reads);

  expect(detail.value).toBe('neu');
});

test('late_failures_stand_side_by_side_until_the_same_thing_succeeds', () => {
  forgetLate();
  tellLate({ key: 'one', what: 'Plan nicht freigegeben' }, new Error());
  tellLate({ key: 'two', what: 'Notiz nicht gelöscht' }, new Error());
  expect(late.newest?.text).toBe('Notiz nicht gelöscht: Versuch es noch einmal.');

  succeeded('two');
  expect(late.newest?.text).toBe('Plan nicht freigegeben: Versuch es noch einmal.');
  tellLate({ key: 'two', what: 'Notiz nicht gelöscht' }, new Error());
  late.close('two');
  expect(late.newest?.key).toBe('one');
  forgetLate();
});
