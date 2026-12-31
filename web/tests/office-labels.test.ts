import { expect, test } from 'vitest';
import { OfficeCamera } from '../src/office/camera/camera';
import type { Free } from '../src/office/camera/shots';
import { rooms } from '../src/office/floor/rooms';
import { seats } from '../src/office/floor/seats';
import { headOf, roomCorner, type Project } from '../src/office/labels/anchors';
import { arrange, type Placed } from '../src/office/labels/arrange';
import { shiftOf, type Head, type LabelBox } from '../src/office/labels/boxes';
import { atOnce, type Last, type Now } from '../src/office/labels/place';
import type { Rect } from '../src/office/labels/rects';
import { headBoxes } from '../src/office/labels/heads';
import { isFar, isUnasked, rankOfPerson } from '../src/office/labels/rank';
import { bubble } from '../src/office/labels/words';
import type { Place, ViewId } from '../src/office/office';

const view: Rect = { left: 0, top: 0, right: 800, bottom: 600 };

const box = (id: string, rank: number, x: number, y: number, over: Partial<LabelBox> = {}) => ({
  id,
  width: 100,
  height: 20,
  lift: 23,
  avoids: true,
  rank,
  x,
  y,
  ...over,
});

const rectOf = (one: LabelBox, x: number, y: number): Rect => ({
  left: x - one.width / 2,
  top: y - one.height,
  right: x + one.width / 2,
  bottom: y,
});

const overlap = (a: Rect, b: Rect) =>
  a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;

// with the little room two names keep between them
const near = (a: Rect, b: Rect) =>
  overlap({ left: a.left - 3, top: a.top - 2, right: a.right + 3, bottom: a.bottom + 2 }, b);

interface Around {
  heads?: Head[];
  last?: Record<string, Partial<Last>>;
  view?: Rect;
  now?: Partial<Now>;
}

const settled: Last = {
  shown: true,
  level: 0,
  side: 0,
  told: false,
  spoken: false,
  since: Infinity,
  moved: Infinity,
  toldFor: Infinity,
  spokenFor: Infinity,
};

// where a placed label is drawn once it rests
const spotOf = (one: LabelBox, placed: Placed) => {
  const { side, up } = shiftOf(one, placed);
  return { x: one.x + placed.push.x + side, y: one.y + placed.push.y - up };
};

function run(boxes: LabelBox[], around: Around = {}) {
  const last = new Map(
    Object.entries(around.last ?? {}).map(([id, was]) => [id, { ...settled, ...was }]),
  );
  const { heads = [] } = around;
  const now = { ...atOnce, ...around.now };
  const placed = arrange(boxes, heads, around.view ?? view, last, now);
  return new Map(placed.map((one, index) => [one.id, { ...one, ...spotOf(boxes[index]!, one) }]));
}

const block = (owner: string, left: number, top: number, right: number, bottom: number) => ({
  owner,
  left,
  top,
  right,
  bottom,
});

const everywhere = [block('wall', 0, 0, 800, 600)];

test('no_two_names_overlap', () => {
  const boxes = Array.from({ length: 30 }, (_, index) =>
    box(`p${index}`, 1, 200 + (index % 6) * 40, 100 + (index % 5) * 12),
  );
  const placed = run(boxes);
  const shown = rectsOf(boxes, placed);

  expect(shown.length).toBeGreaterThan(5);
  for (const [index, rect] of shown.entries())
    for (const other of shown.slice(index + 1)) expect(overlap(rect, other)).toBe(false);
});

test('important_name_wins', () => {
  const placed = run([box('other', 1, 400, 300, { lift: 0 }), box('speaking', 5, 400, 300)]);

  expect(placed.get('speaking')).toMatchObject({ shown: true, level: 0 });
  expect(placed.get('other')!.shown).toBe(false);
});

test('a_name_moves_up_before_it_goes', () => {
  const placed = run([box('first', 2, 400, 300), box('second', 1, 420, 300)]);

  expect(placed.get('second')).toMatchObject({ shown: true, level: 1, x: 420, y: 277 });
});

test('a_name_with_no_room_above_goes', () => {
  const boxes = [box('a', 3, 400, 300), box('b', 2, 420, 300), box('c', 1, 410, 300)];

  expect(run(boxes).get('c')!.shown).toBe(false);
});

test('a_name_covers_no_head_but_its_own_is_no_matter', () => {
  const head = (owner: string) => [block(owner, 390, 290, 410, 310)];

  expect(run([box('a', 1, 400, 300)], { heads: head('a') }).get('a')!.level).toBe(0);
  expect(run([box('a', 1, 400, 300)], { heads: head('b') }).get('a')!.level).toBe(1);
});

test('a_room_name_minds_only_names', () => {
  const room = box('room', 4, 400, 300, { avoids: false, lift: 0 });

  expect(run([room], { heads: everywhere }).get('room')!.shown).toBe(true);
});

const later: Partial<Now> = { stay: 0.1, come: 1.5, hold: 1.5 };

test('name_does_not_flicker', () => {
  const person = box('a', 1, 400, 300);
  const after = (was: Partial<Last>, around: Around = {}) =>
    run([person], { now: later, ...around, last: { a: was } }).get('a')!;

  // a name that went stays away for a while, and as long as the camera moves
  expect(after({ shown: false, since: 1 }).shown).toBe(false);
  expect(after({ shown: false, since: 2 }).shown).toBe(true);
  expect(after({ shown: false, since: 2 }, { now: { ...later, calm: false } }).shown).toBe(false);
  expect(after({ shown: false, since: 60 }, { now: { ...later, calm: false } }).shown).toBe(false);
  // one that stands does not leave for a head
  expect(after({ since: 0 }, { heads: everywhere })).toMatchObject({ shown: true, level: 0 });
});

test('a_new_name_waits_until_the_camera_rests', () => {
  const person = box('a', 1, 400, 300);

  expect(run([person], { now: { calm: false } }).get('a')!.shown).toBe(false);
  expect(run([person]).get('a')!.shown).toBe(true);
});

test('a_name_comes_down_only_after_a_while_and_at_rest', () => {
  const person = box('a', 1, 400, 300);
  const level = (moved: number, calm: boolean) =>
    run([person], { now: { ...later, calm }, last: { a: { level: 1, moved } } }).get('a')!.level;

  expect([level(1, true), level(2, false), level(2, true)]).toEqual([1, 1, 0]);
});

test('a_name_comes_back_only_with_room_to_spare', () => {
  const person = box('a', 1, 400, 300, { lift: 0 });
  const close = [block('other', 452, 285, 470, 300)];
  const shown = (was?: Partial<Last>) =>
    run([person], { heads: close, last: was ? { a: was } : {} }).get('a')!.shown;

  expect([shown({}), shown({ shown: false }), shown()]).toEqual([true, false, true]);
});

test('a_name_that_stood_keeps_its_place_before_a_newcomer', () => {
  const boxes = [box('new', 1, 400, 300, { lift: 0 }), box('old', 1, 400, 300, { lift: 0 })];
  const placed = run(boxes, { last: { old: {} } });

  expect(placed.get('old')!.shown).toBe(true);
  expect(placed.get('new')!.shown).toBe(false);
});

test('covered_part_stays_free', () => {
  const covered = { left: 0, top: 64, right: 428, bottom: 600 };
  const placed = run([box('a', 1, 400, 70), box('b', 1, 700, 200)], { view: covered });

  expect(placed.get('a')!.shown).toBe(false);
  expect(placed.get('b')!.shown).toBe(false);
});

test('a_hand_or_speaker_is_shown_without_room_and_others_give_way', () => {
  const boxes = [box('other', 1, 400, 300), box('speaking', 5, 400, 300)];
  const placed = run(boxes, { heads: everywhere });

  expect(placed.get('speaking')!.shown).toBe(true);
  expect(placed.get('other')!.shown).toBe(false);
});

test('a_second_speaker_moves_up_before_it_covers_a_name', () => {
  const boxes = [box('first', 5, 400, 300), box('second', 5, 400, 300)];

  expect(run(boxes).get('second')).toMatchObject({ level: 1 });
});

const rectsOf = (boxes: LabelBox[], placed: ReturnType<typeof run>) =>
  boxes.flatMap((one) => {
    const { shown, x, y, told } = placed.get(one.id)!;
    return shown ? [rectOf(told ? { ...one, ...one.more! } : one, x, y)] : [];
  });

const apart = (rects: Rect[]) =>
  rects.every((rect, index) => rects.slice(index + 1).every((other) => !overlap(rect, other)));

test('hands_and_speakers_never_lie_over_each_other', () => {
  const boxes = ['a', 'b', 'c', 'd'].map((id) => box(id, 5, 400, 300));
  const placed = run(boxes, { heads: everywhere });

  expect(rectsOf(boxes, placed)).toHaveLength(2);
  expect(apart(rectsOf(boxes, placed))).toBe(true);
});

test('a_name_or_title_that_just_came_still_gives_way_to_a_name', () => {
  for (const rank of [1, 4]) {
    const boxes = [box('new', rank, 400, 300, { lift: 0 }), box('hand', 5, 420, 300)];
    const placed = run(boxes, { last: { new: { since: 0 } } });

    expect(placed.get('new')!.shown, String(rank)).toBe(false);
  }
});

test('the_focused_name_is_placed_before_everybody', () => {
  const boxes = [box('speaking', 5, 400, 300), box('focused', 9, 400, 300)];
  const placed = run(boxes, { last: { speaking: { since: 0 } } });

  expect(placed.get('focused')).toMatchObject({ shown: true, level: 0 });
});

const work = { more: { width: 140, height: 35 } };

test('a_name_tells_the_work_where_there_is_room', () => {
  const alone = [box('a', 1, 400, 300, work)];
  expect(run(alone).get('a')!.told).toBe(true);

  const under = [box('a', 1, 400, 300, work), box('b', 1, 400, 272, work)];
  const placed = run(under);
  expect([placed.get('a')!.told, placed.get('b')!.shown, placed.get('b')!.told]).toEqual([
    false,
    true,
    true,
  ]);
  expect(apart(rectsOf(under, placed))).toBe(true);
});

test('the_work_is_left_out_on_a_head_or_outside_the_picture', () => {
  const one = [box('a', 1, 400, 300, work)];

  expect(run(one, { heads: [block('other', 455, 270, 480, 290)] }).get('a')!.told).toBe(false);
  expect(run([box('a', 1, 55, 300, work)]).get('a')!.told).toBe(false);
});

test('the_work_comes_back_only_with_room_to_spare_and_after_a_while', () => {
  const one = [box('a', 1, 400, 300, work)];
  const near = [block('other', 473, 270, 490, 290)];
  const told = (last: Partial<Last>) => run(one, { heads: near, last: { a: last } }).get('a')!.told;

  expect([told({ told: true }), told({ told: false })]).toEqual([true, false]);
  const soon = { now: later, last: { a: { toldFor: 1 } } };
  expect(run(one, soon).get('a')!.told).toBe(false);
});

test('a_speaker_out_of_the_picture_is_not_dragged_into_it', () => {
  expect(run([box('a', 5, 900, 300)]).get('a')!.shown).toBe(false);
});

test('a_focused_name_is_always_shown_inside_the_picture', () => {
  const placed = run([box('a', 9, 900, 5)], { heads: everywhere });

  expect(placed.get('a')).toMatchObject({ shown: true, x: 750, y: 20 });
});

test('a_name_never_named_stays_hidden', () => {
  expect(run([box('a', -1, 400, 300)]).get('a')!.shown).toBe(false);
});

const ahead: Partial<Now> = { stay: 0.1, come: 0.5 };

test('a_name_gives_way_before_another_reaches_it', () => {
  const boxes = [
    box('first', 2, 400, 300, { lift: 0 }),
    box('second', 1, 520, 300, { lift: 0, drift: { x: -300, y: 0 } }),
  ];
  const last = { first: {}, second: {} };

  expect(run(boxes, { last }).get('second')!.shown).toBe(true);
  expect(run(boxes, { last, now: ahead }).get('second')!.shown).toBe(false);
});

test('a_camera_jump_is_not_looked_far_ahead', () => {
  const boxes = [
    box('first', 2, 400, 300, { lift: 0 }),
    box('second', 1, 700, 300, { lift: 0, drift: { x: -9000, y: 0 } }),
  ];

  expect(run(boxes, { last: { first: {}, second: {} }, now: ahead }).get('second')!.shown).toBe(
    true,
  );
});

test('two_names_that_move_together_stay', () => {
  const drift = { x: 300, y: 0 };
  const boxes = [box('a', 2, 400, 300, { drift }), box('b', 1, 504, 300, { drift })];

  expect(run(boxes, { last: { a: {}, b: {} }, now: ahead }).get('b')).toMatchObject({
    shown: true,
    level: 0,
  });
});

const seenAt = (up: number) => ({ from: { side: 0, up } });

test('a_name_waits_until_the_leaving_one_is_gone', () => {
  const coming = box('a', 1, 400, 300);
  const gone = box('gone', -1, 400, 300);

  expect(run([coming, { ...gone, ...seenAt(0) }], { now: ahead }).get('a')!.shown).toBe(false);
  expect(run([coming, gone], { now: ahead }).get('a')!.shown).toBe(true);
});

test('a_name_does_not_glide_across_another', () => {
  // seen above the one that stands, its own place is below
  const boxes = [
    box('standing', 2, 400, 278, { lift: 0 }),
    box('above', 1, 400, 300, { ...seenAt(46), lift: 23 }),
  ];
  const last = { standing: {}, above: { level: 2 } };

  expect(run(boxes, { last, now: ahead }).get('above')!.shown).toBe(false);
});

test('the_way_of_a_gliding_name_is_taken', () => {
  // seen at its head on the way up, somebody else would stand in the way
  const boxes = [
    box('rising', 2, 400, 300, { ...seenAt(0), lift: 80 }),
    box('between', 1, 400, 260, { lift: 0 }),
  ];
  const heads = [block('other', 390, 290, 410, 310)];
  const placed = run(boxes, { heads, last: { rising: {} }, now: ahead });

  expect(placed.get('rising')!.level).toBe(1);
  expect(placed.get('between')!.shown).toBe(false);
});

test('a_name_holds_still_until_its_way_is_free', () => {
  const rising = box('a', 1, 400, 300, seenAt(0));
  const gone = box('gone', -1, 400, 274, seenAt(0));
  const heads = [block('other', 390, 290, 410, 310)];
  const moved = (boxes: LabelBox[]) => run(boxes, { heads, last: { a: {} }, now: ahead }).get('a');

  expect(moved([rising])).toMatchObject({ level: 1, waits: false });
  expect(moved([rising, gone])).toMatchObject({ level: 1, waits: true });
});

test('everybody_who_waits_is_named_side_by_side_or_higher', () => {
  const boxes = ['a', 'b', 'c', 'd'].map((id) => box(id, 7, 400, 300));
  const placed = run(boxes, { heads: everywhere });

  expect(rectsOf(boxes, placed)).toHaveLength(4);
  expect(apart(rectsOf(boxes, placed))).toBe(true);
});

const talking = { speech: { width: 200, height: 40 } };

test('a_bubble_gives_way_to_whoever_waits_and_never_lifts_its_name', () => {
  const boxes = [box('speaking', 5, 400, 300, talking), box('du', 7, 400, 260)];
  const placed = run(boxes);

  expect(placed.get('du')).toMatchObject({ shown: true, level: 0 });
  expect(placed.get('speaking')).toMatchObject({ shown: true, level: 0 });
  expect(placed.get('speaking')!.bubble?.raise).not.toBe(0);
});

test('a_name_with_a_bubble_stays_close_above_its_head', () => {
  const boxes = [box('first', 5, 400, 300, talking), box('second', 5, 420, 300, talking)];
  const placed = run(boxes);

  expect([placed.get('first')!.level, placed.get('second')!.level]).toEqual([0, 1]);
});

test('a_name_keeps_off_the_names_of_bubbles', () => {
  const boxes = [box('speaking', 5, 400, 300, talking), box('other', 1, 400, 250)];

  expect(run(boxes).get('other')).toMatchObject({ shown: true, level: 1 });
});

test('a_speaker_who_stands_is_not_thrown_out_by_a_newcomer', () => {
  const boxes = [box('new', 5, 400, 300, { lift: 0 }), box('standing', 5, 400, 300, { lift: 0 })];
  const placed = run(boxes, { last: { standing: { since: 0 } } });

  expect([placed.get('standing')!.shown, placed.get('new')!.shown]).toEqual([true, false]);
});

test('an_important_name_is_pushed_sideways_but_never_down', () => {
  expect(run([box('a', 7, 20, 300)]).get('a')).toMatchObject({ shown: true, x: 50, y: 300 });
  expect(run([box('a', 7, 400, 12)]).get('a')!.shown).toBe(false);
});

test('the_face_that_is_looked_at_stays_free', () => {
  const face = [{ ...block('looked', 380, 250, 420, 300), kept: true }];

  for (const rank of [1, 5, 7]) {
    const placed = run([box('near', rank, 400, 290)], { heads: face }).get('near')!;
    if (!placed.shown) continue;
    const rect = rectOf(box('near', rank, 400, 290), placed.x, placed.y);
    expect(overlap(rect, face[0]!), String(rank)).toBe(false);
  }
});

test('boxes_keep_their_size_while_the_camera_moves', () => {
  const one = [box('a', 1, 400, 300, work)];
  const told = (was: boolean) =>
    run(one, { now: { calm: false }, last: { a: { told: was } } }).get('a')!.told;

  expect([told(true), told(false)]).toEqual([true, false]);
});

test('the_work_does_not_grow_over_a_fading_name', () => {
  const boxes = [box('a', 1, 400, 300, work), box('gone', -1, 400, 272, seenAt(0))];

  expect(run(boxes).get('a')!.told).toBe(false);
});

const facing = { id: 'a', x: 4, z: 5, seated: 1 };
const flat: Project = ({ x, y, z }) => ({ x: x * 100, y: z * 100 - y * 50, depth: 0 });

test('a_name_belongs_above_the_head', () => {
  expect(headOf(facing, flat)).toMatchObject({ x: 400, y: 425 });
  expect(headOf({ ...facing, seated: 0 }, flat).y).toBeLessThan(425);
});

test('nobody_is_named_behind_the_camera', () => {
  const behind: Project = () => ({ x: 400, y: 300, depth: 2 });

  expect(headOf(facing, behind).depth).toBeGreaterThanOrEqual(1);
  expect(roomCorner(rooms[0]!, behind, 'solid').depth).toBeGreaterThanOrEqual(1);
});

test('sitting_down_moves_the_name_without_a_jump', () => {
  const heights = Array.from(
    { length: 101 },
    (_, index) => headOf({ ...facing, seated: index / 100 }, flat).y,
  );

  for (const [index, height] of heights.slice(1).entries())
    expect(Math.abs(height - heights[index]!)).toBeLessThan(1);
});

test('rank_follows_what_matters', () => {
  const plain = {
    focused: false,
    chosen: false,
    hovered: false,
    speaking: false,
    hand: false,
    elsewhere: false,
    unasked: false,
    id: 'x',
    role: 'backend',
  };
  const rank = (over: Partial<typeof plain>) => rankOfPerson({ ...plain, ...over });

  expect([
    rank({ focused: true, elsewhere: true }),
    rank({ chosen: true }),
    rank({ hovered: true, unasked: true }),
    rank({ speaking: true }),
    rank({ hand: true }),
    rank({ id: 'ceo' }),
    rank({ role: 'cto' }),
    rank({}),
    rank({ elsewhere: true, speaking: true }),
    rank({ unasked: true, speaking: true }),
  ]).toEqual([9, 8, 6, 5, 7, 7, 2, 1, -1, -1]);
});

test('person_view_and_walk_ask_only_for_some', () => {
  const near = { x: 3, z: 0 };
  const far = { x: 8, z: 0 };
  const ceo = { x: 0, z: 0 };
  const person: Place = { level: 'person', person: 'a' };
  const walk: Place = { level: 'walk' };
  const unasked = (place: Place, at: typeof near, speaking = false, hand = false) =>
    isUnasked(place, { speaking, hand }, at, ceo);

  expect([
    unasked(person, near),
    unasked(person, far, true),
    unasked(person, far, false, true),
  ]).toEqual([true, false, false]);
  expect([unasked(walk, near), unasked(walk, far, true), unasked(walk, far, false, true)]).toEqual([
    false,
    true,
    false,
  ]);
  expect(unasked({ level: 'overview' }, far)).toBe(false);
  expect([isFar(walk, far, ceo), isFar(walk, near, ceo), isFar(person, far, ceo)]).toEqual([
    true,
    false,
    false,
  ]);
});

test('long_speech_waits_for_a_closer_look', () => {
  const long = 'a'.repeat(47);

  expect([bubble(long, true), bubble(long, false)]).toEqual(['', long]);
  expect(bubble('a'.repeat(46), true)).toHaveLength(46);
});

const project10: Project = ({ x, y, z }) => ({ x: x * 100, y: z * 100 - y * 100, depth: 0 });

test('a_head_reaches_to_just_under_the_name', () => {
  const [head] = headBoxes([facing], project10);
  const anchor = headOf(facing, project10);

  expect(head).toMatchObject({ owner: 'a' });
  expect(head!.top).toBeGreaterThanOrEqual(anchor.y);
  expect(head!.bottom - head!.top).toBeCloseTo(30);
  expect((head!.left + head!.right) / 2).toBeCloseTo(anchor.x);
});

const atDesks = seats
  .filter((seat) => !/^(planning|sofa)-/.test(seat.id))
  .slice(0, 30)
  .map(({ id, x, z }) => ({ id, x, z, seated: 1 }));

const windows = [
  [2560, 1440],
  [1440, 900],
  [820, 1180],
  [390, 844],
] as const;

const places: readonly [ViewId, Place][] = [
  ['solid', { level: 'overview' }],
  ['dots', { level: 'floor' }],
  ['dots', { level: 'overview' }],
];

// the real camera, standing at the place at once
function seenFrom(id: ViewId, place: Place, { width, height, edges }: Free): Project {
  const camera = new OfficeCamera();
  camera.free({ width, height });
  camera.cover(edges);
  camera.view(id, 1);
  camera.go(place);
  camera.step(0, { figure: () => null });
  return (point) => camera.project(point);
}

const peopleBoxes = (project: Project, size: { width: number; height: number }, rank: number) =>
  atDesks.map((figure) => {
    const { x, y } = headOf(figure, project);
    return { id: figure.id, avoids: true, ...size, lift: 22, rank, x, y: y - 2 };
  });

test('every_name_is_at_its_head_and_only_names_and_heads_move_it', () => {
  expect(atDesks).toHaveLength(30);
  const counts: Record<string, number> = {};

  for (const [width, height] of windows)
    for (const [id, place] of places) {
      const edges = { top: 64, right: 0, bottom: 90, left: 0 };
      const project = seenFrom(id, place, { width, height, edges });
      const heads = headBoxes(atDesks, project);
      const boxes = peopleBoxes(project, { width: 74, height: 19 }, 1);
      const view = { left: 0, top: 64, right: width, bottom: height - 90 };
      const placed = arrange(boxes, heads, view, new Map());
      const shown = boxes.flatMap((one, index) => {
        const { shown, level } = placed[index]!;
        if (!shown) return [];
        const { x, y } = spotOf(one, placed[index]!);
        // never away from its own head
        expect([x, y]).toEqual([one.x, one.y - level * one.lift]);
        return [{ one, level, rect: rectOf(one, x, y) }];
      });

      for (const [index, { one, level, rect }] of shown.entries()) {
        const foreign = (list: Head[], at: Rect) =>
          list.some((other) => other.owner !== one.id && overlap(at, other));
        expect(foreign(heads, rect)).toBe(false);
        expect(shown.slice(index + 1).some((other) => overlap(rect, other.rect))).toBe(false);
        // up only where a head or a name is in the way
        if (level) {
          const rest = rectOf(one, one.x, one.y);
          const named = shown.some((other) => other.one !== one && near(rest, other.rect));
          expect(rest.top < view.top || named || foreign(heads, rest)).toBe(true);
        }
      }
      counts[`${width}x${height} ${id} ${place.level}`] = shown.length;
      expect(shown.length).toBeGreaterThan(width < 820 ? 0 : 9);
    }
  console.info(counts);
});

test('every_hand_and_speaker_is_named_in_all_windows', () => {
  for (const [width, height] of windows)
    for (const [id, place] of places) {
      const free = { width, height, edges: { top: 0, right: 0, bottom: 0, left: 0 } };
      const project = seenFrom(id, place, free);
      const view = { left: 0, top: 0, right: width, bottom: height };

      for (const one of peopleBoxes(project, { width: 190, height: 70 }, 5)) {
        const [placed] = arrange([one], headBoxes(atDesks, project), view, new Map());
        const onScreen = one.x >= 0 && one.x <= width && one.y >= 0 && one.y <= height;
        expect(placed!.shown, `${width} ${id} ${one.id}`).toBe(onScreen);
      }
    }
});

test('the_visited_name_steps_off_a_head_behind_it', () => {
  const heads = [
    { ...block('chosen', 390, 302, 410, 322), kept: true },
    block('behind', 385, 281, 415, 299),
  ];
  const placed = run([box('chosen', 9, 400, 300)], { heads }).get('chosen')!;

  expect(placed.shown).toBe(true);
  expect(overlap(rectOf(box('chosen', 9, 0, 0), placed.x, placed.y), heads[1]!)).toBe(false);
});

test('who_waits_stays_as_readable_under_the_pointer', () => {
  const waiting = {
    id: 'a',
    role: 'dev',
    focused: false,
    chosen: false,
    hovered: false,
    speaking: false,
    hand: true,
    elsewhere: false,
    unasked: false,
  };

  expect(rankOfPerson({ ...waiting, hovered: true })).toBe(rankOfPerson(waiting));
});
