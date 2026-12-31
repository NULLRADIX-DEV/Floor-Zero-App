import { expect, test } from 'vitest';
import { fullTime, when } from '../src/parts/when';

const berlin = 'Europe/Berlin';
const written = (at: string, now: string, zone = berlin) => when(new Date(at), new Date(now), zone);

test.for([
  ['2026-12-30T14:24:00+01:00', '14:24'],
  ['2026-12-30T00:00:00+01:00', '00:00'],
  ['2026-12-30T23:59:00+01:00', '23:59'],
  ['2026-12-29T23:59:00+01:00', 'gestern 23:59'],
  ['2026-12-29T00:00:00+01:00', 'gestern 00:00'],
  ['2026-12-28T23:59:00+01:00', '28.12.'],
  ['2026-03-05T09:00:00+01:00', '05.03.'],
  ['2026-12-31T02:00:00+01:00', 'morgen 02:00'],
  ['2027-01-03T02:00:00+01:00', '03.01.'],
] as const)('today_yesterday_and_older_are_written_differently %s', ([at, text]) => {
  expect(written(at, '2026-12-30T14:30:00+01:00')).toBe(text);
});

test('day_changes_at_midnight_of_the_zone', () => {
  const at = '2026-12-29T23:30:00Z';

  expect(written(at, '2026-12-30T08:00:00Z', berlin)).toBe('00:30');
  expect(written(at, '2026-12-30T08:00:00Z', 'UTC')).toBe('gestern 23:30');
  expect(written(at, '2026-12-30T08:00:00Z', 'America/New_York')).toBe('gestern 18:30');
});

test('yesterday_survives_the_new_year_and_the_change_of_the_clock', () => {
  expect(written('2026-12-31T23:50:00+01:00', '2027-01-01T00:10:00+01:00')).toBe('gestern 23:50');
  expect(written('2026-03-28T00:30:00+01:00', '2026-03-29T23:30:00+02:00')).toBe('gestern 00:30');
  expect(written('2026-10-25T00:30:00+02:00', '2026-10-25T23:30:00+01:00')).toBe('00:30');
});

test('full_time_names_day_and_year', () => {
  expect(fullTime(new Date('2026-12-28T14:24:00+01:00'), berlin)).toBe(
    'Montag, 28. Dezember 2026 um 14:24',
  );
});
