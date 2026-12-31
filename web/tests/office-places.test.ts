import { expect, test } from 'vitest';
import { pace } from '../src/motion/pace';
import { seats } from '../src/office/floor/seats';
import { deskPlace } from '../src/office/labels/deskPlace';
import { archiveSpots, pauseSpots, planningSpots } from '../src/office/floor/spots';
import type { Spot } from '../src/office/floor/shapes';
import { between, randomOf } from '../src/office/random';
import { goalOf } from '../src/office/sim/goal';
import { pausesAt } from '../src/office/sim/pauses';
import { Places } from '../src/office/sim/places';
import type { Activity, OfficePerson } from '../src/office/state';
import { person } from './support/officePeople';

const now = 1_000_000_000_000;
const activities: Activity[] = [
  'writing',
  'searching',
  'running',
  'talking',
  'thinking',
  'planning',
  'reviewing',
  'waiting',
  'free',
];
const roles = ['cto', 'dev-manager', 'allrounder', 'backend', 'devops', 'frontend', 'tester'];

const crew = (count: number, over: Partial<OfficePerson> = {}) =>
  Array.from({ length: count }, (_, index) =>
    person(`p${String(index).padStart(2, '0')}`, { role: 'worker', ...over }),
  );

const goalsOf = (people: readonly OfficePerson[]) =>
  new Map(people.map((one) => [one.id, goalOf(one, now)]));

const placed = (people: readonly OfficePerson[], places = new Places(), at = now) =>
  places.take(goalsOf(people), people, at);

const ids = (spots: Iterable<Spot>) => [...spots].map((spot) => spot.id);
const deskIds = new Set(seats.filter((seat) => seat.chair).map((seat) => seat.id));

test('same_minute_gives_the_same_pause_on_two_devices', () => {
  const free = crew(6).map((one) => one.id);
  const first = pausesAt(free, now);

  expect(pausesAt([...free].reverse(), now)).toEqual(first);
  expect(first.size).toBe(6);
  expect(new Set(ids(first.values())).size).toBe(6);

  const hour = Array.from({ length: 40 }, (_, slot) =>
    ids(pausesAt(free, now + slot * pace.pauseSlot * 1000).values()).join(),
  );
  expect(new Set(hour).size).toBeGreaterThan(20);
});

test('table_tennis_needs_two', () => {
  const pairs = pauseSpots.filter((spot) => spot.pair !== null);
  let chats = 0;

  for (let slot = 0; slot < 200; slot += 1) {
    const at = now + slot * pace.pauseSlot * 1000;
    for (const count of [1, 2, 5, 14]) {
      const used = new Set(
        ids(
          pausesAt(
            crew(count).map((one) => one.id),
            at,
          ).values(),
        ),
      );
      for (const spot of pairs) {
        expect(used.has(spot.id)).toBe(used.has(spot.pair!));
        if (used.has(spot.id)) chats += 1;
      }
      if (count === 1) expect(pairs.some((spot) => used.has(spot.id))).toBe(false);
      if (count <= 5) expect(used.size).toBe(count);
    }
  }

  expect(chats).toBeGreaterThan(0);
});

test('more_free_people_than_pause_places_sit_at_their_desks', () => {
  const people = crew(20, { activity: 'free' });
  const places = placed(people);
  const atDesk = [...places.values()].filter(
    (spot) => deskIds.has(spot.id) && spot.pose === 'rest',
  );

  expect(places.size).toBe(20);
  expect(atDesk.length).toBe(20 - pauseSpots.length);
});

test('nobody_shares_a_place', () => {
  const random = randomOf('companies');
  const pick = <T>(list: readonly T[]) => list[Math.floor(between(random, 0, list.length))]!;
  const memory = new Places();

  for (let round = 0; round < 300; round += 1) {
    const people = crew(30).map((one, index) => ({
      ...one,
      role: index < roles.length ? roles[index]! : 'worker',
      activity: pick(activities),
      since: now - between(random, 0, 200_000),
      partner: `p${String(Math.floor(between(random, 0, 30))).padStart(2, '0')}`,
      hand: random() < 0.05,
    }));
    const places = placed(people, memory, now + round * 7000);

    expect(places.size).toBe(30);
    expect(new Set(ids(places.values())).size).toBe(30);
  }
});

test('full_archive_keeps_people_at_their_desks', () => {
  const people = crew(7, { activity: 'searching', since: now - 500_000 });
  const places = placed(people);
  const shelves = new Set(ids(archiveSpots));
  const outside = [...places.values()].filter((spot) => !shelves.has(spot.id));

  expect(outside.length).toBe(7 - archiveSpots.length);
  for (const spot of outside) {
    expect(deskIds.has(spot.id)).toBe(true);
    expect(spot.pose).toBe('read');
  }
});

test('who_came_first_keeps_the_place_in_the_archive', () => {
  const memory = new Places();
  const late = person('z', { activity: 'searching', since: now - 100_000 });
  const first = placed([late], memory).get('z')!;
  const early = person('a', { activity: 'searching', since: now - 900_000 });

  expect(placed([early, late], memory).get('z')).toEqual(first);
});

test('cto_stands_at_the_board', () => {
  const board = planningSpots[0]!.id;
  const planners = crew(8, { activity: 'planning' });
  const cto = person('zz', { role: 'cto', activity: 'planning' });
  const memory = new Places();

  expect(placed(planners, memory).get('p00')!.id).toBe(board);
  expect(placed([...planners, cto], memory).get('zz')!.id).toBe(board);
  expect(new Set(ids(placed([...planners, cto], memory).values())).size).toBe(9);
});

test('reviewer_stands_behind_a_sitting_partner', () => {
  const author = person('a', { role: 'backend' });
  const reviewers = ['b', 'c'].map((id) =>
    person(id, { activity: 'reviewing', partner: 'a', role: 'tester' }),
  );
  const places = placed([author, ...reviewers]);

  expect(places.get('b')!.id).toBe('behind-backend');
  expect(deskIds.has(places.get('c')!.id)).toBe(true);

  const away = placed([{ ...author, activity: 'free' }, reviewers[0]!]);
  expect(away.get('b')!.id).toBe('tester');
});

test('talking_keeps_the_present_spot', () => {
  const memory = new Places();
  const rester = person('a', { activity: 'free' });
  const there = placed([rester], memory).get('a')!;

  expect(placed([{ ...rester, activity: 'talking' }], memory).get('a')).toEqual(there);
});

test('desk_is_kept_while_others_come_and_go', () => {
  const memory = new Places();
  const stays = person('m', { role: 'worker' });
  const desk = placed([person('a', { role: 'worker' }), stays], memory).get('m')!.id;
  const newcomers = [person('b', { role: 'worker' }), person('c', { role: 'allrounder' })];

  expect(placed([stays, ...newcomers], memory).get('m')!.id).toBe(desk);
  expect(placed([...newcomers, stays], memory).get('c')!.id).toBe('allrounder');
  expect(placed([{ ...stays, activity: 'free' }], memory).get('m')!.id).not.toBe(desk);
  expect(placed([stays], memory).get('m')!.id).toBe(desk);
});

test('own_desk_goes_to_its_role_first', () => {
  const people = [...crew(12), person('x', { role: 'frontend' })];

  expect(placed(people).get('x')!.id).toBe('frontend');
});

const at = (slot: number) => now + slot * pace.pauseSlot * 1000;
const reviewer = (id: string, partner: string, over: Partial<OfficePerson> = {}) =>
  person(id, { role: 'worker', activity: 'reviewing', partner, ...over });
const poses = (people: readonly OfficePerson[], places = new Places()) => {
  const goals = goalsOf(people);
  const spots = places.take(goals, people, now);
  return Object.fromEntries(
    people.map((one) => [one.id, goals.get(one.id)!.pose ?? spots.get(one.id)!.pose]),
  );
};

test('reviewer_of_an_absent_partner_reads_at_the_own_desk', () => {
  const people = [person('a', { activity: 'free' }), reviewer('b', 'a'), reviewer('c', 'gone')];

  expect(poses(people)).toMatchObject({ b: 'read', c: 'read' });
});

test('second_reviewer_does_not_push_out_the_first', () => {
  const places = new Places();
  const author = person('a', { role: 'backend' });
  placed([author, reviewer('c', 'a')], places);
  const both = [author, reviewer('b', 'a', { since: -1 }), reviewer('c', 'a')];

  expect(placed(both, places).get('c')!.id).toBe('behind-backend');
  expect(deskIds.has(placed(both, places).get('b')!.id)).toBe(true);
});

test('order_of_the_list_does_not_decide_who_stands', () => {
  const companies = [
    [person('a', { role: 'backend' }), reviewer('b', 'a'), reviewer('c', 'a', { since: -1 })],
    [reviewer('r1', 'gone'), reviewer('r2', 'r1')],
    [reviewer('x', 'y'), reviewer('y', 'x')],
    [reviewer('a', 'x'), reviewer('x', 'y'), reviewer('y', 'z'), reviewer('z', 'x')],
  ];

  for (const people of companies) {
    const spots = (list: readonly OfficePerson[]) =>
      Object.fromEntries([...placed(list)].map(([id, spot]) => [id, spot.id]));
    expect(spots([...people].reverse())).toEqual(spots(people));
  }
});

test('reviewer_of_a_sitting_reviewer_stands_behind', () => {
  const places = placed([reviewer('r2', 'r1'), reviewer('r1', 'gone')]);

  expect(places.get('r2')!.id).toBe(`behind-${places.get('r1')!.id}`);
});

test('one_of_a_circle_sits_down_and_the_next_stands_behind', () => {
  const places = placed([reviewer('y', 'x'), reviewer('x', 'y')]);

  expect(deskIds.has(places.get('x')!.id)).toBe(true);
  expect(places.get('y')!.id).toBe(`behind-${places.get('x')!.id}`);
});

test('who_already_stands_stays_standing_when_the_circle_closes', () => {
  const places = new Places();
  placed([reviewer('y', 'gone'), reviewer('x', 'y')], places);
  const circle = placed([reviewer('y', 'x'), reviewer('x', 'y')], places);

  expect(circle.get('x')!.id).toBe(`behind-${circle.get('y')!.id}`);
});

test('nobody_stands_behind_the_desk_of_somebody_in_the_planning_room', () => {
  const drawer = person('z', { role: 'cto', activity: 'planning' });
  const author = person('a', { activity: 'planning' });
  const places = placed([drawer, author, reviewer('b', 'a')]);

  expect(places.get('a')!.seat).not.toBeNull();
  expect(deskIds.has(places.get('b')!.id)).toBe(true);
});

test('newcomers_to_the_archive_go_in_the_order_they_started', () => {
  const searching = (id: string, ago: number) =>
    person(id, { role: 'worker', activity: 'searching', since: now - ago });
  const people = [
    searching('a', 30_000),
    searching('b', 40_000),
    searching('c', 50_000),
    searching('d', 60_000),
    searching('e', 70_000),
  ];
  const places = placed(people);

  expect(places.get('e')!.id).toBe(archiveSpots[0]!.id);
  expect(deskIds.has(places.get('a')!.id)).toBe(true);
});

test('nobody_moves_up_when_a_shelf_gets_free', () => {
  const places = new Places();
  const [a, b] = crew(2, { activity: 'searching', since: now - 100_000 });
  const second = placed([a!, b!], places).get(b!.id)!;

  expect(placed([b!], places).get(b!.id)).toEqual(second);
});

test('who_draws_at_the_board_keeps_it_without_a_cto', () => {
  const board = planningSpots[0]!.id;
  const places = new Places();
  const late = person('p05', { activity: 'planning' });
  placed([late], places);
  const early = person('p00', { activity: 'planning' });

  expect(placed([early, late], places).get('p05')!.id).toBe(board);
  expect(placed([late, early]).get('p00')!.id).toBe(board);
});

test('a_talker_in_the_pause_room_moves_nobody_else', () => {
  const people = crew(6, { activity: 'free' });
  let talks = 0;

  for (let slot = 0; slot < 60; slot += 1) {
    const places = new Places();
    const before = placed(people, places, at(slot));
    const talker = people.find((one) => before.get(one.id)!.pair === null);
    if (!talker) continue;
    const talking = people.map((one) =>
      one === talker ? { ...one, activity: 'talking' as const } : one,
    );

    expect(placed(talking, places, at(slot))).toEqual(before);
    talks += 1;
  }

  expect(talks).toBeGreaterThan(40);
});

test('nobody_plays_alone_when_the_other_end_is_closed', () => {
  const closed = new Set(['table-tennis-2', 'bar-2']);

  for (let slot = 0; slot < 100; slot += 1) {
    const used = ids(pausesAt(['a', 'b', 'c', 'd'], at(slot), closed).values());

    expect(used.length).toBe(4);
    for (const id of ['table-tennis-1', 'table-tennis-2', 'bar-1', 'bar-2'])
      expect(used).not.toContain(id);
  }
});

test('people_change_their_pause_at_different_moments', () => {
  const changes = crew(20).map(({ id }) => {
    const spot = (second: number) => pausesAt([id], now + second * 1000).get(id)!.id;
    let second = 1;
    while (spot(second) === spot(second - 1)) second += 1;
    return second % pace.pauseSlot;
  });

  expect(new Set(changes).size).toBeGreaterThan(10);
});

test('people_have_wishes_of_their_own', () => {
  const alone = crew(20).map(({ id }) => pausesAt([id], now).get(id)!.id);

  expect(new Set(alone).size).toBeGreaterThan(4);
});

test('more_people_than_desks_leaves_some_out', () => {
  const people = crew(45);
  const places = placed(people);

  expect(places.size).toBeGreaterThan(30);
  expect(places.size).toBeLessThan(45);
  expect(new Set(ids(places.values())).size).toBe(places.size);
});

// the goal is held by Steady while the state of the person already moved on
const holding = (...held: readonly OfficePerson[]) => {
  const places = new Places();
  const goals = goalsOf(held);
  placed(held, places);
  return (people: readonly OfficePerson[]) => places.take(goals, people, now);
};

test('held_reviewer_stays_while_the_person_already_reads', () => {
  const author = person('a', { role: 'backend' });
  const take = holding(author, reviewer('b', 'a'));

  const places = take([author, person('b', { role: 'worker', activity: 'running' })]);

  expect(places.get('b')!.id).toBe('behind-backend');
});

test('held_reviewer_stays_while_the_person_already_reviews_another', () => {
  const author = person('a', { role: 'backend' });
  const other = person('c', { role: 'frontend' });
  const take = holding(author, other, reviewer('b', 'a'));

  const places = take([author, other, reviewer('b', 'c')]);

  expect(places.get('b')!.id).toBe('behind-backend');
});

test('somebody_outside_a_circle_stands_behind_its_member', () => {
  const places = placed([
    reviewer('a', 'x'),
    reviewer('x', 'y'),
    reviewer('y', 'z'),
    reviewer('z', 'x'),
  ]);

  expect(places.get('a')!.id).toBe(`behind-${places.get('x')!.id}`);
});

test('unknown_role_sits_with_its_team', () => {
  const writer = person('writer', { team: 'Qualität' });
  const stranger = person('stranger', { team: 'Vertrieb' });
  const places = new Places();
  placed([writer, stranger], places);
  const roomOfDesk = (id: string) => seats.find((seat) => seat.id === places.deskOf(id))!.room;

  expect(roomOfDesk('writer')).toBe('quality');
  expect(roomOfDesk('stranger')).toBe('dev');
});

test('unknown_role_is_listed_in_the_room_of_its_team', () => {
  expect(deskPlace('writer', 'Qualität').room).toBe('quality');
  expect(deskPlace('writer', 'Vertrieb').room).toBe('dev');
  expect(deskPlace('tester', 'Entwicklung').room).toBe('quality');
});
