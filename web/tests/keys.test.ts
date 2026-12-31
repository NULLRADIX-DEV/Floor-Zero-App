import { expect, test, vi } from 'vitest';
import { heldBy, keyFor, keyLabel, keys, withOffice } from '../src/frame/keys';
import type { OfficeKey } from '../src/office/office';

const inside = (field: boolean) => ({ closest: () => (field ? {} : null) });
const press = (key: string, more: object = {}, field = false) =>
  keyFor({ key, target: inside(field), ...more } as unknown as KeyboardEvent, false);

test('the_digits_open_the_views', () => {
  const shown: string[] = [];
  const act = { show: (id: string) => shown.push(id), write() {}, close() {} };
  for (const digit of '12345678') press(digit)!.run(act, true);

  expect(shown).toEqual([
    'chats',
    'todos',
    'log',
    'projects',
    'plans',
    'memory',
    'accounts',
    'settings',
  ]);
});

test('keys_do_nothing_while_typing', () => {
  expect(press('2', {}, true)).toBeUndefined();
  expect(press('/', {}, true)).toBeUndefined();
  expect(press('Escape', {}, true)).toBeDefined();
});

test.each(['ctrlKey', 'altKey', 'metaKey', 'defaultPrevented'])('nothing_with_%s', (flag) => {
  expect(press('2', { [flag]: true })).toBeUndefined();
  expect(press('Escape', { [flag]: true })).toBeUndefined();
});

test('nothing_while_a_dialog_is_open', () => {
  const event = { key: 'Escape', target: inside(false) } as unknown as KeyboardEvent;

  expect(keyFor(event, true)).toBeUndefined();
});

test('the_keys_of_the_office_stay_free', () => {
  const taken = keys.map(({ key }) => key.toLowerCase());

  for (const key of ['w', 'a', 's', 'd', 'e', 'v', 'shift']) expect(taken).not.toContain(key);
  expect(new Set(taken).size).toBe(taken.length);
});

const officeKey = (key: string, hold?: boolean): OfficeKey => ({
  key,
  name: key,
  hold,
  run: vi.fn(),
});
const office = ['v', 'w', 'Shift', 'Escape', '+', '-', 'ArrowLeft'].map((key) =>
  officeKey(key, key === 'w' || key === 'Shift'),
);
const all = withOffice(office);
const actions = { show() {}, write() {}, close() {} };

// an element that lies in whatever the given part of a selector names
const lying = (where: string) => ({
  closest: (selector: string) => (selector.includes(where) ? {} : null),
});
const typed = (key: string, more: object = {}, inDialog = false) =>
  keyFor({ key, target: lying('button'), ...more } as unknown as KeyboardEvent, inDialog, all)?.key;
const released = (key: string, more: object = {}) =>
  heldBy({ key, target: lying('textarea'), ...more } as unknown as KeyboardEvent, all)?.key;

test('the_keys_of_the_office_join_the_one_list', () => {
  const listed = all.map(({ key }) => key);

  expect(listed).toEqual([...keys.map(({ key }) => key), 'v', 'w', 'Shift', '+', '-', 'ArrowLeft']);
  expect(all.find(({ key }) => key === 'Escape')?.name).toBe('Schließen oder einen Schritt zurück');
});

test('without_an_office_the_list_is_the_frames', () => {
  expect(withOffice([])).toBe(keys);
});

test('a_key_of_the_office_hears_the_way_down_and_up', () => {
  const walk = all.find(({ key }) => key === 'w')!;
  walk.run(actions, true);
  walk.run(actions, false);

  expect(walk.hold).toBe(true);
  expect(vi.mocked(office[1]!.run).mock.calls).toEqual([[true], [false]]);
});

test('letters_are_read_without_their_case', () => {
  expect(typed('W', { shiftKey: true })).toBe('w');
  expect(typed('V')).toBe('v');
  expect(typed('Shift', { shiftKey: true })).toBe('Shift');
});

test.each(['+', '-', 'ArrowLeft'])('a_held_%s_repeats', (key) => {
  expect(typed(key, { repeat: true })).toBe(key);
});

test.each(['w', 'v', 'Escape', '2', '/'])('a_held_%s_acts_once', (key) => {
  expect(typed(key, { repeat: true })).toBeUndefined();
});

test.each(['input', 'textarea', 'select', '[contenteditable]', '[popover]:popover-open'])(
  'the_office_is_deaf_in %s',
  (where) => {
    for (const key of ['v', 'w', 'Shift', '+', 'ArrowLeft'])
      expect(typed(key, { target: lying(where) })).toBeUndefined();
  },
);

test('escape_still_closes_from_a_field', () => {
  expect(typed('Escape', { target: lying('textarea') })).toBe('Escape');
});

test.each(['ctrlKey', 'altKey', 'metaKey', 'defaultPrevented'])(
  'the_office_hears_nothing_with_%s',
  (flag) => {
    expect(typed('w', { [flag]: true })).toBeUndefined();
  },
);

test('the_office_hears_nothing_behind_a_dialog', () => {
  expect(typed('w', {}, true)).toBeUndefined();
});

test('arrows_and_signs_scroll_inside_a_sheet_or_the_chat', () => {
  const inPart = { target: lying('[data-part]') };

  for (const key of ['ArrowLeft', '+', '-']) expect(typed(key, inPart)).toBeUndefined();
  expect(typed('w', inPart)).toBe('w');
  expect(typed('2', inPart)).toBe('2');
});

test('a_held_key_is_let_go_wherever_the_focus_is', () => {
  expect(released('W', { shiftKey: true, ctrlKey: true, defaultPrevented: true })).toBe('w');
  expect(released('Shift')).toBe('Shift');
  expect(released('v')).toBeUndefined();
  expect(released('2')).toBeUndefined();
});

test.each([
  ['Escape', 'Esc'],
  ['ArrowLeft', '←'],
  ['ArrowRight', '→'],
  ['ArrowUp', '↑'],
  ['ArrowDown', '↓'],
  ['w', 'W'],
  ['Shift', 'Shift'],
  ['/', '/'],
  ['+', '+'],
])('the_key_%s_is_shown_as %s', (key, label) => {
  expect(keyLabel(key)).toBe(label);
});
