import axe from 'axe-core';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { live } from '../src/api/live.svelte';
import { spoken } from '../src/frame/announce.svelte';
import { layout } from '../src/frame/layout.svelte';
import { setMotion } from '../src/motion/timing';
import { chats, newChat, sizeLimit } from '../src/views/chat/chats.svelte';
import { panel } from '../src/views/chat';
import { chatHost, csv, entry, kai, paul } from './support/chatHost';
import { setGuard } from './support/clicks';
import { calm, frames } from './support/frames';
import { mountPlaceholder } from '../src/stage/placeholder/mount';
import { held } from './support/held';

let host: ReturnType<typeof chatHost>;

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  // the tests press the same place faster than a person could mean it
  setGuard(0);
  host = chatHost();
});

afterEach(() => {
  layout.closeChat();
  layout.wide = false;
  live.stop();
  setGuard(undefined);
  vi.unstubAllGlobals();
  sessionStorage.clear();
  for (const key of [newChat, kai, csv, paul, 'born']) chats.draft(key).take();
});

const button = (name: string) => page.getByRole('button', { name, exact: true });
const back = () => button('Chats').last();
const topic = (name: RegExp) =>
  page.getByRole('navigation', { name: 'Themen' }).getByRole('button', { name });
const field = (name = 'Kai') => page.getByRole('textbox', { name: `Nachricht an ${name}` });
const log = () => page.getByRole('log');
const scroller = () => document.querySelector<HTMLElement>('[role="log"]')!;
const said = () => host.requests<{ id: string; text: string; projectIds: string[] }>('chat.say');
const many = (from: number, to: number) =>
  Array.from({ length: to - from + 1 }, (_, index) =>
    entry(`n${from + index}`, kai, {
      at: new Date(2026, 0, 15, 10, from + index).toISOString(),
      text: `Zeile ${from + index}`,
    }),
  );
const topOf = (id: string) =>
  document.querySelector(`[data-entry="${id}"]`)!.getBoundingClientRect().top;

async function open(person = kai) {
  live.start(host.source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  layout.openChat({ kind: 'person', id: person });
  await calm();
  // the company has motion on
  setMotion(false);
}

test('sent_text_appears_at_once_and_stays_once', async () => {
  let release = () => {};
  host.answers['chat.say'] = () => new Promise((done) => (release = () => done(answer())));
  const answer = () => ({
    chatId: kai,
    entry: entry(said()[0]!.id, kai, { sender: 'ceo', text: 'Hallo Kai' }),
  });
  await open();
  await field().fill('Hallo Kai');
  await button('Senden').click();

  await expect.element(log()).toMatchTextContent('wird gesendet');
  await expect.element(field()).toHaveValue('');
  host.arrive(answer().entry);
  release();
  await expect.element(log()).toMatchTextContent('gesendet');
  await expect.element(log()).not.toMatchTextContent('wird gesendet');
  expect(
    log()
      .element()
      .textContent!.match(/Hallo Kai/g),
  ).toHaveLength(1);
});

test('failed_text_goes_back_into_the_field', async () => {
  host.answers['chat.say'] = () => Promise.reject(new Error('gone'));
  await open();
  await field().fill('Bitte nochmal');
  await button('Senden').click();

  await expect.element(page.getByText('Nicht gesendet. Versuch es noch einmal.')).toBeVisible();
  await expect.element(field()).toHaveValue('Bitte nochmal');
  await expect.element(log()).not.toMatchTextContent('Bitte nochmal');
});

test('enter_sends_and_shift_enter_does_not', async () => {
  await open();
  await field().fill('Eins');
  await userEvent.keyboard('{Shift>}{Enter}{/Shift}');
  expect(said()).toHaveLength(0);
  await userEvent.keyboard('Zwei');
  field()
    .element()
    .dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Enter', isComposing: true, bubbles: true }),
    );
  expect(said()).toHaveLength(0);
  await userEvent.keyboard('{Enter}');

  await expect.poll(() => said().map(({ text }) => text)).toEqual(['Eins\nZwei']);
});

test('read_mark_follows', async () => {
  await open();
  window.dispatchEvent(new FocusEvent('focus'));
  host.arrive(entry('unread-1', kai, { read: false }));

  await expect.poll(() => host.requests('chat.read')).toContainEqual({ chatId: kai });
});

test('older_entries_load_above_without_a_jump', async () => {
  host.answers['chat.page'] = ({ before }: { before: string | null }) =>
    before === null ? { entries: many(21, 50), more: true } : { entries: many(1, 20), more: false };
  await open();
  await expect.element(log()).toMatchTextContent('Zeile 50');
  await frames(3);
  scroller().scrollTop = 40;
  const before = topOf('n21');

  await expect.element(log()).toMatchTextContent('Zeile 1');
  await frames(3);
  expect(topOf('n21')).toBeCloseTo(before, 0);
});

test('new_entry_while_reading_above_does_not_scroll', async () => {
  host.answers['chat.page'] = () => ({ entries: many(1, 40), more: false });
  await open();
  await expect.element(log()).toMatchTextContent('Zeile 40');
  await frames(3);
  const atEnd = () => scroller().scrollHeight - scroller().scrollTop - scroller().clientHeight;
  await expect.poll(atEnd).toBeLessThan(2);
  scroller().scrollTop = 200;
  await frames(3);

  host.arrive(entry('later', kai, { at: new Date(2026, 0, 15, 14, 0).toISOString() }));
  await frames(3);
  await expect.element(button('Neue Nachricht')).toBeVisible();
  expect(scroller().scrollTop).toBe(200);
  await button('Neue Nachricht').click();
  await expect.poll(atEnd).toBeLessThan(2);
});

test('talk_with_a_working_person_says_so', async () => {
  await open();
  const line = page.getByText(
    'Kai arbeitet gerade und liest deine Nachricht, ohne von vorn anzufangen.',
  );

  await expect.element(line).toBeVisible();
  layout.openChat({ kind: 'person', id: paul.replace(/7$/, '8') });
  await expect.element(line).not.toBeInTheDocument();
});

test('draft_survives_changing_the_topic', async () => {
  await open();
  await field().fill('Noch nicht fertig');
  await back().click();
  await topic(/^Paul Ebner/).click();
  await expect.element(field('Paul')).toHaveValue('');
  await back().click();
  await topic(/^Kai Nowak/).click();

  await expect.element(field()).toHaveValue('Noch nicht fertig');
});

test('too_large_file_is_refused_before_sending', async () => {
  await open();
  const data = new DataTransfer();
  data.items.add(new File([new Uint8Array(sizeLimit + 1)], 'film.mp4'));
  document
    .querySelector('.chat')!
    .dispatchEvent(new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true }));

  await expect.element(page.getByText(/höchstens 50 MB/)).toBeVisible();
  await button('film.mp4 entfernen').click();
  await expect.element(page.getByText(/höchstens 50 MB/)).not.toBeInTheDocument();
});

test('no_project_means_all', async () => {
  await open();
  await back().click();
  await button('Neues Thema').click();
  await expect.element(button('Alle Projekte')).toBeVisible();
  await field('Helena').fill('Neue Idee');
  await userEvent.keyboard('{Enter}');

  await expect.poll(() => said()[0]?.projectIds).toEqual([]);
});

test('unread_stays_while_reading_above', async () => {
  host.answers['chat.page'] = () => ({ entries: many(1, 40), more: false });
  await open();
  await expect.element(log()).toMatchTextContent('Zeile 40');
  await frames(3);
  scroller().scrollTop = 200;
  await frames(3);
  const before = host.requests('chat.read').length;
  window.dispatchEvent(new FocusEvent('focus'));
  host.arrive(entry('unread-2', kai, { read: false }));
  await frames(5);

  expect(host.requests('chat.read')).toHaveLength(before);
});

test('next_words_after_the_line_below_go_to_its_topic', async () => {
  live.start(host.source);
  await render(App, { panels: [panel], mount: mountPlaceholder });
  await calm();
  setMotion(false);
  host.answers['chat.say'] = ({ id }: { id: string }) => ({
    chatId: 'born',
    entry: entry(id, 'born', { sender: 'ceo', text: 'Neuer Auftrag' }),
  });
  await page.getByPlaceholder('Sag Helena, was ansteht').fill('Neuer Auftrag');
  await userEvent.keyboard('{Enter}');
  await expect.poll(() => document.querySelector('[data-part="chat"] textarea')).not.toBeNull();
  await field('Helena').fill('Nachtrag');
  await userEvent.keyboard('{Enter}');

  await expect.poll(() => said()[1]).toMatchObject({ text: 'Nachtrag', chatId: 'born' });
});

test('every_new_message_is_announced_with_its_sender', async () => {
  await open(csv);
  await frames(5);
  const at = (minute: number) => new Date(2026, 0, 15, 15, minute).toISOString();
  host.arrive(
    entry('x1', csv, { at: at(1), text: '**Erstens**' }),
    entry('x2', csv, { at: at(2), text: 'Zweitens', sender: 'system', personId: null }),
  );

  await expect
    .poll(() => spoken.text)
    .toBe('Neue Nachricht von Kai: Erstens Neue Nachricht: Zweitens');
});

const drawn = async () => {
  await frames(5);
  await calm();
};
const atEnd = () => scroller().scrollHeight - scroller().scrollTop - scroller().clientHeight;

test('the_reader_keeps_the_place_when_the_chat_is_drawn_out', async () => {
  const text = 'ein Satz, der in der schmalen Leiste mehrmals umbricht. '.repeat(3);
  host.answers['chat.page'] = () => ({
    entries: many(1, 40).map((one) => ({ ...one, text: `${one.text}: ${text}` })),
    more: false,
  });
  await open();
  await expect.element(log()).toMatchTextContent('Zeile 40');
  await drawn();
  await expect.poll(atEnd).toBeLessThan(2);
  const entryAt = () => topOf('n15') - scroller().getBoundingClientRect().top;
  scroller().scrollTop += entryAt() - 4;
  await drawn();

  await button('Größer').click();
  await drawn();
  expect(entryAt()).toBeCloseTo(4, 0);
  await button('Kleiner').click();
  await drawn();
  expect(entryAt()).toBeCloseTo(4, 0);
});

const drop = (target: Element, ...files: File[]) => {
  const data = new DataTransfer();
  for (const one of files) data.items.add(one);
  const event = new DragEvent('drop', { dataTransfer: data, bubbles: true, cancelable: true });
  target.dispatchEvent(event);
  return event;
};

test('an_upload_that_failed_is_tried_again', async () => {
  let fails = true;
  class Request {
    status = 200;
    response = { id: 'f1' };
    upload = {};
    onload = () => {};
    onerror = () => {};
    open() {}
    setRequestHeader() {}
    send = () => setTimeout(() => (fails ? this.onerror() : this.onload()));
  }
  vi.stubGlobal('XMLHttpRequest', Request);
  await open();
  sessionStorage.setItem('floorzero.secret', 'secret');
  drop(document.querySelector('.chat')!, new File(['a'], 'liste.csv'));
  await expect.element(page.getByText('Floor Zero ist gerade nicht erreichbar.')).toBeVisible();

  fails = false;
  await button('Noch einmal').click();
  await expect.element(button('Noch einmal')).not.toBeInTheDocument();
  await expect
    .element(page.getByText('Floor Zero ist gerade nicht erreichbar.'))
    .not.toBeInTheDocument();
  await field().fill('Hier');
  await button('Senden').click();
  await expect.poll(() => said()[0]).toMatchObject({ fileIds: ['f1'] });
});

test('a_file_dropped_beside_the_chat_is_not_opened', async () => {
  await open();
  const data = new DataTransfer();
  data.items.add(new File(['a'], 'a.csv'));
  const over = new DragEvent('dragover', { dataTransfer: data, bubbles: true, cancelable: true });
  document.querySelector('header')!.dispatchEvent(over);
  const dropped = drop(document.querySelector('header')!, new File(['a'], 'a.csv'));

  expect([over.defaultPrevented, dropped.defaultPrevented]).toEqual([true, true]);
});

test('nothing_is_read_while_the_window_has_no_focus', async () => {
  await open();
  await drawn();
  window.dispatchEvent(new FocusEvent('blur'));
  const before = host.requests('chat.read').length;
  host.arrive(entry('unread-3', kai, { read: false }));
  await drawn();
  expect(host.requests('chat.read')).toHaveLength(before);

  window.dispatchEvent(new FocusEvent('focus'));
  await expect.poll(() => host.requests('chat.read').length).toBeGreaterThan(before);
});

test('the_answer_of_a_new_topic_does_not_pull_out_of_another_talk', async () => {
  let release = () => {};
  host.answers['chat.say'] = ({ id }: { id: string }) =>
    new Promise(
      (done) =>
        (release = () =>
          done({ chatId: 'born', entry: entry(id, 'born', { sender: 'ceo', text: 'Idee' }) })),
    );
  await open();
  await back().click();
  await button('Neues Thema').click();
  await field('Helena').fill('Idee');
  await userEvent.keyboard('{Enter}');
  await expect.poll(() => said()).toHaveLength(1);
  await back().click();
  await topic(/^Kai Nowak/).click();
  release();
  await drawn();

  await expect.element(field()).toBeVisible();
});

test('older_entries_that_fail_say_so_and_load_again', async () => {
  let fails = true;
  host.answers['chat.page'] = ({ before }: { before: string | null }) => {
    if (before === null) return { entries: many(21, 50), more: true };
    if (fails) return Promise.reject(new Error('gone'));
    return { entries: many(1, 20), more: false };
  };
  await open();
  await expect.element(log()).toMatchTextContent('Zeile 50');
  await drawn();
  scroller().scrollTop = 0;
  await expect.element(page.getByText('Nicht geladen.')).toBeVisible();
  await drawn();
  const line = page.getByText('Nicht geladen.').element();
  expect(line.getBoundingClientRect().top).toBeGreaterThanOrEqual(
    scroller().getBoundingClientRect().top,
  );

  fails = false;
  await button('Noch einmal laden').click();
  await expect.element(log()).toMatchTextContent('Zeile 1');
  await expect.element(button('Ältere anzeigen')).not.toBeInTheDocument();
});

test.for([390, 1440])('esc_in_the_field_leaves_the_focus_in_the_chat at %i', async (width) => {
  await page.viewport(width, 844);
  await open();
  await drawn();
  await field().click();
  await userEvent.keyboard('{Escape}');
  await drawn();

  const names = () => [
    document.activeElement?.tagName,
    document.activeElement?.textContent?.trim().slice(0, 40),
  ];
  expect(
    document.activeElement?.closest('[data-part="chat"]') ?? null,
    names().join(),
  ).not.toBeNull();
});

async function lineFailsUnderTheOpenChat(then: () => Promise<void>) {
  const say = held<unknown>();
  host.answers['chat.say'] = () => say.promise;
  live.start(host.source);
  await render(App, { panels: [panel], mount: undefined });
  await calm();
  setMotion(false);
  await page.getByPlaceholder('Sag Helena, was ansteht').fill('Von unten');
  await userEvent.keyboard('{Enter}');
  layout.openChat();
  await expect.poll(() => document.querySelector('[data-part="chat"] textarea')).not.toBeNull();
  await then();
  say.fail(new Error('gone'));
}

test('a_line_from_below_that_fails_is_told_in_the_open_chat', async () => {
  await lineFailsUnderTheOpenChat(async () => {});

  await expect.element(field('Helena')).toHaveValue('Von unten');
  await expect.element(page.getByText('Nicht gesendet. Versuch es noch einmal.')).toBeVisible();
  await button('Schließen').click();
  await expect.element(page.getByPlaceholder('Sag Helena, was ansteht')).toHaveValue('');
});

test('a_line_from_below_that_fails_is_told_in_another_talk', async () => {
  await lineFailsUnderTheOpenChat(async () => {
    await back().click();
    await topic(/^Kai Nowak/).click();
  });

  await expect.element(page.getByText(/Deine Nachricht an Helena/)).toBeVisible();
  await expect.element(field()).toBeVisible();
  await button('Ansehen').click();
  await expect.element(field('Helena')).toHaveValue('Von unten');
});

test('headings_of_the_drawn_out_chat_are_in_order', async () => {
  layout.wide = true;
  await open(paul);
  await drawn();
  const { violations } = await axe.run(document.querySelector('aside')!, {
    runOnly: ['heading-order'],
  });

  expect(violations).toEqual([]);
});

// a ring reaches out by its offset and its width
const ringOf = (element: Element) => {
  const { outlineOffset, outlineWidth } = getComputedStyle(element);
  const out = parseFloat(outlineOffset) + parseFloat(outlineWidth);
  const { left, right, top, bottom } = element.getBoundingClientRect();
  return { left: left - out, right: right + out, top: top - out, bottom: bottom + out };
};

test('the_ring_of_the_name_stays_clear_of_the_line_below', async () => {
  await page.viewport(390, 844);
  await open();
  await drawn();
  const heading = document.querySelector<HTMLElement>('aside h2')!;
  heading.removeAttribute('data-quiet');
  heading.focus({ focusVisible: true } as FocusOptions);
  const ring = ringOf(heading);

  expect(ring.bottom).toBeLessThanOrEqual(
    document.querySelector('aside .caption')!.getBoundingClientRect().top,
  );
  expect(ring.right - ring.left).toBeLessThan(200);
});

test.for([390, 1440])('the_ring_of_all_projects_covers_no_neighbour at %i', async (width) => {
  await page.viewport(width, 844);
  await open();
  await back().click();
  await button('Neues Thema').click();
  await expect.element(button('Alle Projekte')).toBeVisible();
  button('Alle Projekte')
    .element()
    .focus({ focusVisible: true } as FocusOptions);
  const ring = ringOf(button('Alle Projekte').element());

  for (const other of [button('Datei anhängen').element(), document.querySelector('form label')!]) {
    const box = other.getBoundingClientRect();
    const apart =
      box.right <= ring.left ||
      box.left >= ring.right ||
      box.bottom <= ring.top ||
      box.top >= ring.bottom;
    expect(apart, other.textContent!).toBe(true);
  }
});

test('a_read_mark_that_failed_is_tried_again_at_the_next_press', async () => {
  host.answers['chat.read'] = () => Promise.reject(new Error('gone'));
  await open();
  await drawn();
  window.dispatchEvent(new FocusEvent('focus'));
  host.arrive(entry('unread-4', kai, { read: false }));
  await expect.poll(() => host.requests('chat.read').length).toBeGreaterThan(0);
  await drawn();
  const before = host.requests('chat.read').length;
  await log().click();

  await expect.poll(() => host.requests('chat.read').length).toBeGreaterThan(before);
});

test('the_list_of_topics_has_a_title_and_takes_the_focus_back', async () => {
  await page.viewport(390, 844);
  await open();
  await drawn();
  await userEvent.keyboard('{Escape}');

  await expect.element(page.getByRole('heading', { name: 'Chats' })).toBeVisible();
  await expect.element(topic(/^Kai Nowak/)).toHaveFocus();
});

test('a_long_activity_takes_one_line', async () => {
  await page.viewport(390, 844);
  const doing = 'Liest die ganze Anleitung von vorn bis hinten und schreibt sie neu '.repeat(4);
  live.start(host.source);
  await render(App, { panels: [panel], mount: undefined });
  const people = live.section('people');
  await expect.poll(() => people.get(kai)).toBeTruthy();
  people.set(kai, { ...people.get(kai)!, doing });
  layout.openChat({ kind: 'person', id: kai });
  await calm();

  const line = page.getByTitle(doing).element() as HTMLElement;
  expect(line.clientHeight).toBeLessThanOrEqual(parseFloat(getComputedStyle(line).lineHeight) + 1);
});

test('a_history_that_fails_is_said_like_everywhere', async () => {
  host.answers['chat.page'] = () => Promise.reject(new Error('gone'));
  await open();

  await expect.element(page.getByText('Nicht geladen.')).toBeVisible();
});

test('nothing_is_said_twice_in_a_new_topic', async () => {
  live.start(host.source);
  await render(App, { panels: [panel], mount: undefined });
  layout.openChat();
  await calm();
  await back().click();
  await button('Neues Thema').click();

  await expect
    .element(page.getByText('Helena sucht das Projekt und verteilt die Arbeit.'))
    .toBeVisible();
});

// a send that is answered when the test says so, the new topic is born as "born"
function slowSay() {
  const releases: (() => void)[] = [];
  host.answers['chat.say'] = ({ id, text }: { id: string; text: string }) =>
    new Promise((done) =>
      releases.push(() =>
        done({ chatId: 'born', entry: entry(id, 'born', { sender: 'ceo', text }) }),
      ),
    );
  return () => releases.shift()!();
}

async function newTopic() {
  await back().click();
  await button('Neues Thema').click();
}

test('a_closed_chat_takes_nothing_along', async () => {
  const release = slowSay();
  await open();
  await newTopic();
  await field('Helena').fill('Erstes Thema');
  await userEvent.keyboard('{Enter}');
  await button('Schließen').click();
  await expect.poll(() => document.querySelector('[data-part="chat"]')).toBeNull();
  layout.openChat();
  await drawn();
  await back().click();
  await button('Neues Thema').click();
  await field('Helena').fill('Ganz anderes Thema');
  release();
  await drawn();

  await expect.element(field('Helena')).toHaveValue('Ganz anderes Thema');
});

test('what_was_typed_on_goes_along_although_another_talk_is_shown', async () => {
  const release = slowSay();
  await open();
  await newTopic();
  await field('Helena').fill('Erstes Thema');
  await userEvent.keyboard('{Enter}');
  await field('Helena').fill('Noch dazu');
  await back().click();
  await topic(/^Kai Nowak/).click();
  release();
  await drawn();
  await expect.element(field()).toHaveValue('');

  await newTopic();
  await expect.element(field('Helena')).toHaveValue('');
  expect(chats.draft('born').text).toBe('Noch dazu');
});

test('the_button_is_busy_while_the_line_makes_the_topic', async () => {
  slowSay();
  await lineSends('Von unten');
  layout.openChat();

  await expect.element(button('Senden').last()).toHaveAttribute('aria-busy', 'true');
});

// by its name, the placeholder tells what is on its way
const line = () => page.getByRole('textbox', { name: 'Nachricht an Helena' });

async function lineSends(text: string) {
  live.start(host.source);
  await render(App, { panels: [panel], mount: undefined });
  await calm();
  setMotion(false);
  await line().fill(text);
  await userEvent.keyboard('{Enter}');
}

test('what_is_typed_on_in_the_line_goes_into_its_talk', async () => {
  const release = slowSay();
  await lineSends('Hallo');
  await expect.element(line()).toHaveValue('');
  await line().fill('bitte schnell');
  release();

  await expect.element(field('Helena')).toHaveValue('bitte schnell');
  await button('Schließen').click();
  await expect.element(line()).toHaveValue('');
});

test('a_line_that_fails_gets_its_text_back', async () => {
  const say = held<unknown>();
  host.answers['chat.say'] = () => say.promise;
  await lineSends('Hallo');
  await line().fill('bitte');
  say.fail(new Error('gone'));

  await expect.element(line()).toHaveValue('Hallo bitte');
});

test('the_answer_of_the_line_leaves_an_open_sheet_in_front', async () => {
  await page.viewport(390, 844);
  const release = slowSay();
  await lineSends('Hallo');
  layout.openChat();
  await drawn();
  layout.front = 'sheet';
  release();
  await drawn();

  expect(layout.front).toBe('sheet');
});

test('a_message_a_little_older_than_your_own_is_told', async () => {
  const at = (minute: number) => new Date(2026, 0, 15, 13, minute).toISOString();
  host.answers['chat.page'] = () => ({ entries: many(1, 2), more: false });
  host.answers['chat.say'] = ({ id }: { id: string }) => ({
    chatId: kai,
    entry: entry(id, kai, { sender: 'ceo', text: 'Meins', at: at(40) }),
  });
  await open();
  await drawn();
  await field().fill('Meins');
  await userEvent.keyboard('{Enter}');
  await expect.element(log()).toMatchTextContent('Meins');
  await drawn();
  spoken.text = '';
  host.arrive(entry('older-1', kai, { at: at(30) }));

  await expect.poll(() => spoken.text).toBe('Neue Nachricht von Kai: older-1');
});

// one long answer, each sentence with its number
const sentences = Array.from(
  { length: 60 },
  (_, index) => `Satz ${index + 1} steht hier und geht noch ein Stück weiter.`,
);
const topSentence = () => {
  const text = document.querySelector('[data-entry="essay"]')!;
  const walker = document.createTreeWalker(text, NodeFilter.SHOW_TEXT);
  const edge = scroller().getBoundingClientRect().top;
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    for (const found of node.textContent!.matchAll(/Satz (\d+) /g)) {
      const range = document.createRange();
      range.setStart(node, found.index);
      range.setEnd(node, found.index + 4);
      if (range.getBoundingClientRect().top >= edge) return Number(found[1]);
    }
  }
  return 0;
};

test.for([
  [3, 33],
  [30, 30],
])('a_long_answer_keeps_its_place_in_the_text with %i lines below', async ([below, want]) => {
  host.answers['chat.page'] = () => ({
    entries: [
      entry('essay', kai, {
        at: new Date(2026, 0, 15, 9).toISOString(),
        text: sentences.join(' '),
      }),
      ...many(1, below!),
    ],
    more: false,
  });
  await open();
  await expect.element(log()).toMatchTextContent('Satz 60');
  await drawn();
  const edge = scroller().getBoundingClientRect().top;
  const mark = document.querySelector('[data-entry="essay"]')!;
  for (let step = 0; step < 400 && topSentence() !== want; step += 1) {
    scroller().scrollTop =
      mark.getBoundingClientRect().top - edge + scroller().scrollTop + step * 6;
  }
  expect(topSentence()).toBe(want);
  await drawn();

  await button('Größer').click();
  await drawn();
  // wider, the same words stand in the first lines, a little further in
  expect(Math.abs(topSentence() - want!)).toBeLessThanOrEqual(2);
  await button('Kleiner').click();
  await drawn();
  expect(topSentence()).toBe(want);
});
