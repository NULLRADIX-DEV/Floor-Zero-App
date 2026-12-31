import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { pace } from '../src/motion/pace';
import { stationOf } from '../src/radio/favourite';
import { Radio } from '../src/radio/radio.svelte';
import stations from '../src/radio/stations.json';

const played: string[] = [];
let audio: FakeAudio;
let refused = false;

class FakeAudio extends EventTarget {
  src = '';
  volume = 1;

  constructor() {
    super();
    audio = this;
  }

  play() {
    played.push(this.src);
    return refused ? Promise.reject(new Error('refused')) : Promise.resolve();
  }

  pause() {}
  load() {}
  removeAttribute() {
    this.src = '';
  }
}

const people = Array.from({ length: 40 }, (_, index) => `person-${index}`);
const first = people[0]!;
const other = people.find((person) => stationOf(person).id !== stationOf(first).id)!;
const alike = people.find((p) => p !== first && stationOf(p).id === stationOf(first).id)!;

beforeEach(() => vi.stubGlobal('Audio', FakeAudio));
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  played.length = 0;
  refused = false;
});

test('every_station_is_complete_and_uses_https', () => {
  expect(stations).toHaveLength(5);
  expect(new Set(stations.map((station) => station.id)).size).toBe(5);
  for (const { name, address, page, words } of stations) {
    expect([name, words]).not.toContain('');
    expect(address).toMatch(/^https:\/\//);
    expect(page).toMatch(/^https:\/\//);
  }
});

test('person_always_has_the_same_station', () => {
  for (const person of people) expect(stationOf(person)).toBe(stationOf(person));
  expect(new Set(people.map((person) => stationOf(person).id)).size).toBe(stations.length);
});

test('eight_people_hear_five_different_things', () => {
  const sample = Array.from({ length: 8 }, (_, i) => `00000000-0000-4000-8001-00000000000${i + 1}`);
  const heard = sample.map((person) => stationOf(person).id);

  expect(new Set(heard).size).toBe(stations.length);
  for (const id of heard) expect(heard.filter((other) => other === id).length).toBeLessThan(3);
});

test('nothing_plays_by_itself', () => {
  const radio = new Radio();
  radio.restore(0.2);

  expect([radio.state, radio.heard, radio.station]).toEqual(['silent', null, null]);
  expect(played).toEqual([]);
});

test('second_person_changes_the_station', () => {
  const radio = new Radio();
  radio.play(first);
  radio.play(other);

  expect(radio.heard).toBe(other);
  expect(played).toEqual([stationOf(first).address, stationOf(other).address]);
});

test('same_station_goes_on_for_the_next_person', () => {
  const radio = new Radio();
  radio.play(first);
  radio.play(alike);

  expect(radio.heard).toBe(alike);
  expect(played).toHaveLength(1);
});

test('stop_is_silent', () => {
  const radio = new Radio();
  radio.play(first);
  radio.stop();

  expect([radio.state, radio.heard, audio.src]).toEqual(['silent', null, '']);
});

test('silent_station_is_told', async () => {
  const radio = new Radio();
  radio.play(first);
  expect(radio.state).toBe('loading');
  audio.dispatchEvent(new Event('playing'));
  expect(radio.state).toBe('playing');
  audio.dispatchEvent(new Event('error'));
  expect(radio.state).toBe('trouble');

  radio.play(first);
  expect([radio.state, played.length]).toEqual(['loading', 2]);

  refused = true;
  radio.play(other);
  await vi.waitFor(() => expect(radio.state).toBe('trouble'));
});

test('volume_starts_at_half_and_only_the_ceo_is_told', () => {
  const radio = new Radio();
  const told = vi.fn();
  radio.onvolume = told;
  expect(radio.volume).toBe(0.5);

  radio.restore(0.2);
  radio.play(first);
  expect(audio.volume).toBe(0.2);

  radio.turn(0.8);
  expect([radio.volume, audio.volume]).toEqual([0.8, 0.8]);
  expect(told.mock.calls).toEqual([[0.8]]);
});

test('station_without_an_answer_is_trouble_after_a_while', () => {
  vi.useFakeTimers();
  const radio = new Radio();
  radio.play(first);

  vi.advanceTimersByTime(pace.stationWait * 1000 - 1);
  expect(radio.state).toBe('loading');
  vi.advanceTimersByTime(1);
  expect([radio.state, audio.src]).toEqual(['trouble', '']);

  radio.play(first);
  expect([radio.state, played.length]).toEqual(['loading', 2]);
});

test('station_that_answers_is_left_alone', () => {
  vi.useFakeTimers();
  const radio = new Radio();
  radio.play(first);
  audio.dispatchEvent(new Event('playing'));
  vi.advanceTimersByTime(pace.stationWait * 2000);
  expect(radio.state).toBe('playing');

  audio.dispatchEvent(new Event('waiting'));
  vi.advanceTimersByTime(pace.stationWait * 1000);
  expect(radio.state).toBe('trouble');

  radio.play(first);
  radio.stop();
  vi.advanceTimersByTime(pace.stationWait * 1000);
  expect(radio.state).toBe('silent');
});

test('the_refusal_of_an_earlier_station_is_not_told', async () => {
  const radio = new Radio();
  refused = true;
  radio.play(first);
  refused = false;
  radio.play(other);
  await Promise.resolve();
  await Promise.resolve();

  expect(radio.state).toBe('loading');
});
