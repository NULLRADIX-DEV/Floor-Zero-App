import { beforeEach, describe, expect, test, vi } from 'vitest';
import { announce, spoken } from '../src/frame/announce.svelte';
import { Layout } from '../src/frame/layout.svelte';
import type { PanelEntry } from '../src/frame/panels';

const sizes = {
  head: 64,
  foot: 100,
  margin: 24,
  sheet: 340,
  sheetWide: 640,
  dock: 372,
  dockWide: 760,
};
const view = (id: string, width: PanelEntry['width']) => ({ id, width }) as PanelEntry;

let layout: Layout;

beforeEach(() => {
  layout = new Layout(() => sizes);
  layout.panels = [view('chats', 'dock'), view('todos', 'narrow'), view('log', 'wide')];
  layout.width = 1440;
});

test('opening_a_second_sheet_replaces_the_first', () => {
  layout.openPanel('todos');
  layout.openPanel('log');

  expect(layout.sheet).toBe('log');
  layout.close();
  expect(layout.sheet).toBeNull();
});

test('sheet_and_chat_are_open_together', () => {
  layout.openPanel('todos');
  layout.openChat({ kind: 'person', id: 'kai' });

  expect(layout.sheet).toBe('todos');
  expect(layout.chat).toEqual({ target: { kind: 'person', id: 'kai' } });
});

test('escape_closes_the_topmost', () => {
  layout.openChat();
  layout.openPanel('todos');
  layout.close();
  expect([layout.sheet, layout.chat]).toEqual([null, { target: null }]);

  layout.openPanel('todos');
  layout.openChat();
  layout.close();
  expect([layout.sheet, layout.chat]).toEqual(['todos', null]);
});

test('escape_goes_one_step_back_before_it_closes', () => {
  const back = vi.fn();
  layout.openPanel('todos');
  layout.detail('sheet', { title: 'Anleitung', back });

  layout.close();
  expect(back).toHaveBeenCalledOnce();
  expect([layout.sheet, layout.details.sheet]).toEqual(['todos', undefined]);
  layout.close();
  expect(layout.sheet).toBeNull();
});

test('a_detail_goes_with_its_view', () => {
  const detail = { title: 'Anleitung', back: () => {} };
  layout.openPanel('todos');
  layout.openChat();
  layout.detail('sheet', detail);
  layout.detail('chat', detail);

  layout.openPanel('todos');
  expect(layout.details.sheet).toBe(detail);
  layout.openPanel('log');
  expect(layout.details).toEqual({ chat: detail });
  layout.closeChat();
  expect(layout.details).toEqual({});
});

test('a_view_that_is_not_there_opens_nothing', () => {
  layout.openPanel('memory');

  expect(layout.sheet).toBeNull();
});

test('the_chats_view_opens_in_the_dock', () => {
  layout.openPanel('chats');

  expect(layout.sheet).toBeNull();
  expect(layout.chat).toEqual({ target: null });
});

test('stage_learns_what_is_covered', () => {
  expect(layout.cover).toEqual({ top: 64, right: 0, bottom: 100, left: 0 });

  layout.openPanel('todos');
  expect(layout.cover.left).toBe(364);
  layout.openPanel('log');
  expect(layout.cover.left).toBe(664);

  layout.openChat();
  expect(layout.cover.right).toBe(372);
  layout.wide = true;
  expect(layout.cover.right).toBe(760);

  layout.width = 390;
  expect(layout.cover).toMatchObject({ left: 390, right: 0 });
});

test.each([
  [1440, 760, true],
  [1180, 700, true],
  [900, 420, true],
  [820, 372, false],
])('the_drawn_out_chat_leaves_the_head_its_room at %i', (width, dock, canWiden) => {
  layout.width = width;
  layout.openChat();
  layout.wide = true;

  expect([layout.dockWidth, layout.dockSpace, layout.cover.right]).toEqual([dock, dock, dock]);
  expect(layout.canWiden).toBe(canWiden);
});

test('in_a_narrow_window_the_chat_takes_all_of_it', () => {
  layout.width = 700;
  layout.openChat();

  expect([layout.dockWidth, layout.dockSpace, layout.cover.right]).toEqual([700, 0, 700]);
});

test('the_same_news_is_not_said_again_within_5s', () => {
  const now = vi.spyOn(performance, 'now').mockReturnValue(0);
  announce('Neue Frage.');
  now.mockReturnValue(4999);
  announce('Neue Frage.');
  expect(spoken.text).toBe('Neue Frage.');

  now.mockReturnValue(5000);
  announce('Neue Frage.');
  expect(spoken.text).toBe('Neue Frage.\u00a0');
  now.mockRestore();
});

test('bars_of_the_office_cover_more_than_head_and_foot', () => {
  layout.headSpace = 100;
  layout.footSpace = 160;
  expect(layout.cover).toMatchObject({ top: 100, bottom: 160 });

  layout.headSpace = 20;
  layout.footSpace = 0;
  expect(layout.cover).toMatchObject({ top: 64, bottom: 100 });
});

test('close_says_whether_something_was_open', () => {
  expect(layout.close()).toBe(false);

  layout.openPanel('todos');
  layout.detail('sheet', { title: 'Anleitung', back: () => {} });
  layout.openChat();
  expect([layout.close(), layout.close(), layout.close()]).toEqual([true, true, true]);
  expect(layout.close()).toBe(false);
});

test('a_chat_opened_again_keeps_its_target', () => {
  const target = { kind: 'person', id: 'kai' } as const;
  layout.openChat(target);

  layout.openChat();
  expect(layout.chat).toEqual({ target });
  layout.openPanel('chats');
  expect(layout.chat).toEqual({ target });

  layout.openChat(null);
  expect(layout.chat).toEqual({ target: null });
});

test('a_talk_from_the_office_closes_at_once', () => {
  const target = { kind: 'person', id: 'kai' } as const;
  const detail = { title: 'Kai', back: () => {} };

  layout.openTalk(target);
  layout.detail('chat', detail);
  layout.write();
  layout.openChat();
  layout.close();
  expect(layout.chat).toBeNull();

  layout.openTalk(target);
  layout.openChat(target);
  layout.detail('chat', detail);
  layout.close();
  expect(layout.chat).not.toBeNull();
});

describe('a low panel', () => {
  beforeEach(() => {
    layout.panels = [view('chats', 'dock'), { ...view('figure', 'narrow'), low: true }];
    layout.height = 844;
    layout.openPanel('figure');
  });

  test('takes_the_lower_part_of_a_narrow_window', () => {
    layout.width = 390;

    expect(layout.low).toBe(true);
    expect(layout.covers).toBe(false);
    expect(layout.coversFoot).toBe(true);
    expect(layout.lowHeight).toBe(464);
    expect(layout.cover).toEqual({ top: 64, right: 0, bottom: 464, left: 0 });
  });

  test('is_an_ordinary_sheet_in_a_wide_window', () => {
    expect(layout.low).toBe(false);
    expect(layout.coversFoot).toBe(false);
    expect(layout.cover).toEqual({ top: 64, right: 0, bottom: 100, left: 364 });
  });

  test('is_covered_by_the_chat', () => {
    layout.width = 390;
    layout.openChat();

    expect(layout.low).toBe(false);
    expect(layout.covers).toBe(true);
  });
});

test('a_crumb_of_the_office_is_hidden', () => {
  layout.width = 1100;
  layout.openPanel('log');
  expect(layout.squeezed).toBe(false);

  layout.openChat();
  expect(layout.squeezed).toBe(true);

  layout.width = 1440;
  expect(layout.squeezed).toBe(false);

  layout.width = 0;
  expect(layout.squeezed).toBe(false);
});
