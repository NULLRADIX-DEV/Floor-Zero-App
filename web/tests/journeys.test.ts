import { expect, test } from 'vitest';
import { newsBetween, type Picture } from '../src/journeys/news';
import { Outbox } from '../src/parts/outbox.svelte';
import { rules } from '../src/journeys/rules';

const picture = (over: Partial<Picture> = {}): Picture => ({
  orders: new Map(),
  asks: new Set(),
  ...over,
});

const order = (state: 'running' | 'done') => ({ state, isTodo: true });

const ids = (count: number) => Array.from({ length: count }, (_, index) => `id-${index}`);

test('every_row_of_the_table_has_a_rule', () => {
  expect(rules).toEqual({
    sent: {
      from: ['chat-line'],
      to: ['entry', 'chat-nav'],
      then: ['person', 'desk'],
      look: 'bubble',
    },
    ordered: { from: ['helena'], to: ['desk', 'person'], look: 'card' },
    asked: { from: ['person', 'desk'], to: ['card', 'chat-nav'], look: 'card' },
    done: { from: ['desk', 'person'], to: ['todo', 'todo-nav'], look: 'tick' },
    ticked: { look: 'row' },
    sheet: { look: 'width' },
    chat: { look: 'slide' },
  });
});

test('a_new_order_a_new_ask_and_a_finished_order_are_news', () => {
  const before = picture({ orders: new Map([['a', order('running')]]) });
  const now = picture({
    orders: new Map([
      ['a', order('done')],
      ['b', order('running')],
    ]),
    asks: new Set(['q']),
  });

  expect(newsBetween(before, now)).toEqual([
    { trigger: 'asked', id: 'q' },
    { trigger: 'done', id: 'a' },
    { trigger: 'ordered', id: 'b' },
  ]);
});

test('what_was_already_there_is_no_news', () => {
  const same = () => picture({ orders: new Map([['a', order('done')]]), asks: new Set(['q']) });

  expect(newsBetween(same(), same())).toEqual([]);
});

test('parts_of_an_order_bring_no_done_card', () => {
  const part = (state: 'running' | 'done') => ({ ...order(state), isTodo: false });
  const before = picture({ orders: new Map([['a', part('running')]]) });
  const now = picture({ orders: new Map([['a', part('done')]]) });

  expect(newsBetween(before, now)).toEqual([]);
});

test('more_than_six_changes_keep_only_what_needs_the_ceo', () => {
  const now = picture({
    orders: new Map(ids(20).map((id) => [id, order('running')])),
    asks: new Set(['q', 'r']),
  });

  expect(newsBetween(picture(), now)).toEqual([
    { trigger: 'asked', id: 'q' },
    { trigger: 'asked', id: 'r' },
  ]);
});

test('a_sentence_whose_entry_came_is_taken_though_its_answer_fails', async () => {
  let arrive!: () => void;
  const box = new Outbox({
    onFlow: () => () => {},
    call: (async () => {
      arrive();
      throw new Error('gone');
    }) as never,
  });
  const request = box.request({
    chatId: null,
    text: 'Hallo',
    projectIds: [],
    fileIds: [],
    planFirst: false,
  });
  let taken: Promise<boolean> | undefined;
  box.said = (_request, isTaken) => (taken = isTaken);
  arrive = () => box.arrived({ id: request.id, chatId: 'talk' } as never);

  await box.send(request, () => {});

  expect(await taken).toBe(true);
});
