import { dirname, join, relative } from 'node:path';
import { describe, expect, test } from 'vitest';
import { pieces } from '../src/office/floor/pieces';
import { homeOf } from '../src/office/camera/levels';
import { Feeds } from '../src/office/feeds';
import { furnish, installed } from '../src/office/scene/workshop';
import { Sim } from '../src/office/sim/sim';
import type { OfficeState } from '../src/office/state';
import type { Place } from '../src/office/office';
import { frameOf } from '../src/office/views/frame';
import { ViewSwitch } from '../src/office/views/switch';
import { pageRect } from '../src/office/where';
import { person } from './support/officePeople';
import { read, sources } from './support/source';

const state = (over: Partial<OfficeState> = {}): OfficeState => ({
  people: [],
  ceo: person('ceo').look,
  plan: null,
  doneToday: 3,
  needsYou: 1,
  ...over,
});

function feeds() {
  let time = Date.parse('2026-01-01T12:00:00Z');
  const counts = { working: 1, waiting: 0, archive: 0, pause: 0 };
  const boards: unknown[] = [];
  const days: unknown[] = [];
  let glows = 0;
  let near: string | null = null;
  const met: (string | null)[] = [];
  const feed = new Feeds(
    () => new Date(time),
    { counts: () => ({ ...counts }), nearby: () => near },
    {
      boards: (plan, numbers) => void boards.push([plan, numbers]),
      daylight: (day) => void days.push(day),
      glow: () => void (glows += 1),
    },
    (person) => void met.push(person),
  );
  const after = (seconds: number) => {
    time += seconds * 1000;
    return feed.update();
  };
  const stand = (person: string | null) => void (near = person);
  return { feed, after, counts, boards, days, met, stand, glows: () => glows };
}

describe('feeds', () => {
  test('boards_get_numbers_at_most_once_per_second', () => {
    const { feed, after, counts, boards } = feeds();
    feed.take(state());
    expect(after(0)).toBe(true);
    expect(boards).toEqual([
      [null, { working: 1, waiting: 0, archive: 0, pause: 0, doneToday: 3, needsYou: 1 }],
    ]);
    counts.working = 2;
    after(0.5);
    expect(boards).toHaveLength(1);
    after(0.5);
    expect(boards).toHaveLength(2);
    expect(after(5)).toBe(false);
    expect(boards).toHaveLength(2);
    feed.take(state({ plan: { title: 'acme/shop', steps: 4, done: 1 } }));
    after(1);
    expect(boards).toHaveLength(3);
  });

  test('daylight_comes_once_per_minute', () => {
    const { after, days } = feeds();
    after(0);
    after(30);
    expect(days).toHaveLength(1);
    after(30);
    expect(days).toHaveLength(2);
  });

  test('tree_glows_when_somebody_leaves_the_archive', () => {
    const { after, counts, glows } = feeds();
    counts.archive = 1;
    after(0);
    after(1);
    expect(glows()).toBe(0);
    counts.archive = 0;
    after(1);
    expect(glows()).toBe(1);
  });
});

test('somebody_near_is_told_when_it_changes', () => {
  const { feed, met, stand } = feeds();
  stand('mira');
  feed.meet(false);
  expect(met).toEqual([]);
  feed.meet(true);
  feed.meet(true);
  feed.meet(false);
  expect(met).toEqual(['mira', null]);
});

describe('frame', () => {
  const sim = () => {
    const made = new Sim({ now: 0, motion: true });
    made.set(state({ people: [person('backend')] }));
    return made;
  };
  const moment = {
    seconds: 0.1,
    motion: true,
    width: 640,
    height: 360,
    ratio: 1,
    pointer: null,
    hovered: null,
  };
  const frame = (place: Place) =>
    frameOf(sim(), { lens: { distance: 10, spread: 0.25 }, place } as never, moment);

  test('the_zoom_is_pixels_per_metre', () => {
    expect(frame({ level: 'overview' }).zoom).toBeCloseTo(72, 9);
  });

  test('other_rooms_go_dark_only_at_a_room_or_a_person', () => {
    expect(frame({ level: 'overview' }).room).toBeNull();
    expect(frame({ level: 'room', room: 'quality' }).room?.id).toBe('quality');
    expect(frame({ level: 'person', person: 'backend' }).room?.id).toBe('dev');
  });
});

test('every_view_has_a_home', () => {
  expect(homeOf('dots')).toEqual({ level: 'floor' });
  expect(homeOf('solid')).toEqual({ level: 'overview' });
});

test('the_switch_names_the_next_view_and_the_one_to_see', async () => {
  const views = ['solid', 'dots', 'third'].map((id) => ({
    id,
    ready: Promise.resolve(),
    share: () => {},
  }));
  const change = new ViewSwitch(views);
  await Promise.resolve();
  expect(change.next).toBe('dots');
  change.want('third');
  expect(change.next).toBe('solid');
  change.step(0.4, false);
  expect(change.shown).toBe('solid');
  change.step(0.7, false);
  expect(change.shown).toBe('third');
});

describe('place_on_the_page', () => {
  const screen = { left: 10, top: 20, width: 800, height: 600 };
  const bare = { top: 0, right: 0, bottom: 0, left: 0 };
  const box = { min: { x: 100, y: 100, z: 0 }, max: { x: 140, y: 180, z: 0 } };
  const flat = (point: { x: number; y: number }) => ({ x: point.x, y: point.y, depth: 0.5 });

  test('the_corners_make_a_rect_in_page_coordinates', () => {
    expect(pageRect(box, flat, screen, bare)).toEqual({ x: 110, y: 120, width: 40, height: 80 });
  });

  test('outside_the_free_part_there_is_none', () => {
    expect(pageRect(box, flat, screen, { ...bare, left: 200 })).toBeNull();
    expect(pageRect(box, flat, screen, { ...bare, top: 90 })).not.toBeNull();
    expect(pageRect(box, flat, { ...screen, width: 90 }, bare)).toBeNull();
  });

  test('behind_the_camera_there_is_none', () => {
    const behind = () => ({ x: 120, y: 140, depth: 1.2 });
    expect(pageRect(box, behind, screen, bare)).toBeNull();
  });
});

test('every_kind_of_furniture_has_a_builder', () => {
  expect(furnish(pieces, installed()).missing).toEqual([]);
});

test('the_ceo_knows_who_is_near_without_greeting', () => {
  const sim = new Sim({ now: 0, motion: true });
  sim.set(state({ people: [person('allrounder')] }));
  const there = sim.figure('allrounder')!;
  expect(sim.nearby()).toBeNull();
  sim.walkTo(there.x + 1, there.z);
  for (let i = 0; i < 1200; i += 1) sim.step(1 / 60, i * 16);
  expect(sim.nearby()).toBe('allrounder');
});

test('three_is_not_in_the_first_script', () => {
  const imports =
    /^\s*(?:import|export)\s+(?!type\b)[^'"]*?from\s+'([^']+)'|^\s*import\s+'([^']+)'/gm;
  const seen = new Set<string>();
  const foreign = new Set<string>();
  const follow = (file: string) => {
    if (seen.has(file)) return;
    seen.add(file);
    for (const [, named, bare] of read(file).matchAll(imports)) {
      const from = (named ?? bare)!;
      if (!from.startsWith('.')) {
        foreign.add(from);
        continue;
      }
      const base = relative('.', join(dirname(file), from)).replaceAll('\\', '/');
      const found = ['', '.ts', '.svelte', '.svelte.ts', '.js']
        .map((end) => base.replace(/\.js$/, '') + end)
        .find((one) => sources.includes(one));
      if (found) follow(found);
    }
  };
  follow('src/main.ts');
  expect(seen.size).toBeGreaterThan(3);
  expect([...foreign].filter((name) => name.startsWith('three'))).toEqual([]);
  expect([...seen].filter((file) => file.startsWith('src/office/mount'))).toEqual([]);
});
