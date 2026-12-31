import { expect, test } from 'vitest';
import { CallProblem } from '../src/api/call';
import { failed, failures, notLoaded } from '../src/parts/failures';

test('a_failed_action_says_what_did_not_happen', () => {
  const say = failed(failures.save);

  expect(say(new CallProblem('failed'))).toBe('Nicht gespeichert. Versuch es noch einmal.');
  expect(say(new CallProblem('database'))).toBe(failures.save);
  expect(say(new Error('boom'))).toBe(failures.save);
  expect(notLoaded).toBe('Nicht geladen.');
});

test('the_host_keeps_its_sentence_where_it_refused_or_never_answered', () => {
  const say = failed(failures.approve);
  const refused = new CallProblem('refused', 'Der Plan ist schon alt.');

  expect(say(refused)).toBe('Der Plan ist schon alt.');
  expect(say(new CallProblem('offline'))).toBe('Floor Zero ist gerade nicht erreichbar.');
  expect(say(new CallProblem('closed'))).toBe(new CallProblem('closed').message);
});
