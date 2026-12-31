import { expect, test } from 'vitest';
import { readNumber } from '../src/parts/readNumber';

test('a_whole_number_has_to_fit_into_the_host', () => {
  expect(readNumber('2147483647')).toBe(2_147_483_647);
  expect(readNumber('2147483648')).toBeNull();
});
