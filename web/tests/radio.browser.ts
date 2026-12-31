import axe from 'axe-core';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import { live } from '../src/api/live.svelte';
import { setMotion } from '../src/motion/timing';
import { ceoId } from '../src/office/state';
import Listen from '../src/radio/Listen.svelte';
import { radio } from '../src/radio/radio.svelte';
import '../src/look/base.css';
import { pushingSample } from './support/pushing';
import { silence } from './support/silence';

const station = vi.hoisted(() => ({
  id: 'own',
  name: 'Stille',
  address: '',
  page: 'https://example.org/radio',
  words: 'ruhig leer',
}));
vi.mock('../src/radio/favourite', () => ({ stationOf: () => station }));

const sound = silence();
const play = vi.spyOn(HTMLMediaElement.prototype, 'play');
let kai = '';
let mira = '';

const button = (name: string) => page.getByRole('button', { name, exact: true });

beforeEach(async () => {
  setMotion(false);
  station.address = sound;
  live.start(pushingSample().source);
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  const idOf = (name: string) =>
    [...live.section('people').values()].find((person) => person.name.startsWith(name))!.id;
  kai = idOf('Kai');
  mira = idOf('Mira');
});

afterEach(() => {
  radio.stop();
  radio.restore(0.5);
  radio.onvolume = undefined;
  live.stop();
  play.mockClear();
});

test('nothing_plays_by_itself', async () => {
  await render(Listen, { person: kai });

  await expect.element(button('Mithören')).toBeVisible();
  expect(play).not.toHaveBeenCalled();
  expect(radio.state).toBe('silent');
  expect(document.querySelector('audio')).toBeNull();
});

test('nobody_to_listen_with_shows_nothing', async () => {
  const { container } = await render(Listen, { person: ceoId });

  expect(container.textContent!.trim()).toBe('');
  expect(container.querySelector('button')).toBeNull();
});

test('leaving_the_person_goes_on_and_a_second_click_stops', async () => {
  const view = await render(Listen, { person: kai });
  await button('Mithören').click();
  await vi.waitFor(() => expect(radio.state).toBe('playing'));
  await expect.element(page.getByRole('paragraph')).toMatchTextContent('Kai hört Stille');
  await expect
    .element(page.getByRole('link', { name: 'Stille' }))
    .toHaveAttribute('href', station.page);

  await view.rerender({ person: mira });
  expect(radio.state).toBe('playing');
  await expect.element(page.getByRole('paragraph')).toMatchTextContent('Kai hört Stille');
  await expect.element(button('Mithören')).toBeVisible();

  await button('Aus').click();
  expect(radio.state).toBe('silent');
  await expect.element(page.getByRole('paragraph')).not.toBeInTheDocument();
});

test('silent_station_is_told', async () => {
  station.address = 'data:audio/wav;base64,AAAA';
  await render(Listen, { person: kai });
  await button('Mithören').click();

  await expect.element(page.getByRole('alert')).toHaveTextContent('Der Sender antwortet nicht.');

  station.address = sound;
  await button('Noch einmal').click();
  await vi.waitFor(() => expect(radio.state).toBe('playing'));
  await expect.element(page.getByRole('alert')).not.toBeInTheDocument();
});

test('radio_works_with_the_keyboard', async () => {
  const told = vi.fn();
  radio.onvolume = told;
  await render(Listen, { person: kai });

  await userEvent.tab();
  await userEvent.keyboard('{Enter}');
  await vi.waitFor(() => expect(radio.state).toBe('playing'));
  await expect.element(button('Aus')).toHaveFocus();

  await userEvent.tab({ shift: true });
  await userEvent.keyboard('{ArrowRight}');
  expect(radio.volume).toBeCloseTo(0.51);
  expect(told).toHaveBeenLastCalledWith(radio.volume);
  expect(
    (await axe.run(document.body, { rules: { region: { enabled: false } } })).violations,
  ).toEqual([]);

  await userEvent.tab();
  await userEvent.keyboard('{Enter}');
  expect(radio.state).toBe('silent');
});

const playedOn = () => play.mock.contexts.at(-1) as HTMLMediaElement;

async function playing(): Promise<void> {
  await button('Mithören').click();
  await vi.waitFor(() => expect(radio.state).toBe('playing'));
}

test('off_lets_go_of_the_sound_itself', async () => {
  await render(Listen, { person: kai });
  await playing();

  await button('Aus').click();

  expect(playedOn().paused).toBe(true);
  expect(playedOn().getAttribute('src')).toBeNull();
});

test('a_pause_from_outside_ends_the_listening', async () => {
  await render(Listen, { person: kai });
  await playing();

  playedOn().pause();

  await vi.waitFor(() => expect(radio.state).toBe('silent'));
  await expect.element(button('Mithören')).toBeVisible();
});

test('the_line_has_an_off_when_nobody_is_chosen', async () => {
  const view = await render(Listen, { person: kai });
  await playing();

  await view.rerender({ person: null });

  await expect.element(button('Aus')).toBeVisible();
});

test('somebody_who_leaves_takes_the_radio_along', async () => {
  const { source, push } = pushingSample();
  live.start(source);
  await vi.waitFor(() => expect(live.section('people').size).toBeGreaterThan(0));
  await render(Listen, { person: kai });
  await playing();

  push({ name: 'people', items: [], removed: [kai] });

  await vi.waitFor(() => expect(radio.state).toBe('silent'));
  await expect.element(page.getByText('Du hört', { exact: false })).not.toBeInTheDocument();
});

test('a_pointer_on_the_volume_gives_the_keys_back', async () => {
  await render(Listen, { person: kai });
  await playing();

  await page.getByRole('slider', { name: 'Lautstärke' }).click();

  expect(document.activeElement!.tagName).not.toBe('INPUT');
});

test('the_trouble_stays_in_one_row', async () => {
  station.address = 'data:audio/wav;base64,AAAA';
  await render(Listen, { person: kai });
  await button('Mithören').click();
  await expect.element(page.getByRole('alert')).toBeVisible();

  const middle = (element: Element) => {
    const { top, height } = element.getBoundingClientRect();
    return top + height / 2;
  };
  const said = page.getByRole('alert').element();
  expect(Math.abs(middle(said) - middle(button('Noch einmal').element()))).toBeLessThan(6);
});
