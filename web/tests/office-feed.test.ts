import { flushSync } from 'svelte';
import { afterEach, expect, test, vi } from 'vitest';
import { Live } from '../src/api/live.svelte';
import type {
  ActivityKind,
  ApprovalView,
  LiveChange,
  MomentView,
  PersonView,
  PlanView,
  QuestionView,
} from '../src/api/types.gen';
import { standardLook } from '../src/office/figure/look';
import { OfficeFeed } from '../src/office/feed/feed.svelte';
import { officeStateOf, type OfficeSections } from '../src/office/feed/officeState';
import type { Office } from '../src/office/office';
import { ceoId, type OfficeMoment, type OfficeState } from '../src/office/state';
import { clock, sampleCompany } from '../src/sample/company';
import { sampleSource } from '../src/sample/sampleSource';
import { ScriptedSource } from './support/scriptedSource';

const now = new Date(clock);
const sample = () => sampleCompany().sections;
const byId = <T extends { id: string }>(items: readonly T[]) =>
  new Map(items.map((item) => [item.id, item]));

function sections(over: Partial<ReturnType<typeof sample>> = {}): OfficeSections {
  const all = { ...sample(), ...over };
  return {
    people: byId(all.people),
    questions: byId(all.questions),
    approvals: byId(all.approvals),
    orders: byId(all.orders),
    plans: byId(all.plans),
    figures: byId(all.figures),
  };
}

const state = (over: Parameters<typeof sections>[0] = {}) => officeStateOf(sections(over), now);

const worker = (): PersonView => ({ ...sample().people[0]!, id: 'one' });
const open = (over: Partial<QuestionView> = {}): QuestionView => ({
  ...sample().questions[0]!,
  id: 'question',
  personId: 'one',
  blocking: true,
  state: 'open',
  ...over,
});
const asked = (over: Partial<ApprovalView> = {}): ApprovalView => ({
  ...sample().approvals[0]!,
  id: 'approval',
  personId: 'one',
  state: 'open',
  ...over,
});
const quiet = { questions: [], approvals: [], plans: [], orders: [], figures: [] };
const handOf = (over: Parameters<typeof sections>[0]) =>
  state({ ...quiet, people: [worker()], ...over }).people[0]!.hand;

test('every_activity_reaches_the_office', () => {
  const activities: ActivityKind[] = [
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
  const people = activities.map((activity) => ({ ...worker(), id: activity, activity }));

  const shown = state({ ...quiet, people }).people;

  expect(shown.map((person) => person.activity)).toEqual(activities);
  expect(shown[0]).toEqual({
    id: 'writing',
    name: 'Helena Voss',
    role: 'cto',
    title: 'CTO',
    team: 'Leitung',
    activity: 'writing',
    doing: 'Bespricht mit dir den nächsten Schritt',
    since: Date.parse(people[0]!.since),
    hand: false,
    partner: null,
    look: standardLook('writing', 'cto'),
  });
});

test('figures_give_partner_and_look', () => {
  const look = { ...standardLook('x', 'cto'), cloth: 0.5 };
  const figures = [
    { id: 'one', partnerId: 'two', look },
    { id: ceoId, partnerId: null, look },
  ];

  const shown = state({ ...quiet, people: [worker()], figures });

  expect(shown.people[0]).toMatchObject({ partner: 'two', look });
  expect(shown.ceo).toEqual(look);
  expect(state(quiet).ceo).toEqual(standardLook(ceoId, ceoId));
});

test('blocking_question_raises_the_hand', () => {
  expect(handOf({ questions: [open()] })).toBe(true);
});

test('harmless_question_does_not', () => {
  expect(handOf({ questions: [open({ blocking: false })] })).toBe(false);
});

test('approval_raises_the_hand', () => {
  expect(handOf({ approvals: [asked()] })).toBe(true);
  expect(handOf({ approvals: [asked({ state: 'granted' })] })).toBe(false);
});

test('answered_question_lowers_it', () => {
  expect(handOf({ questions: [open({ state: 'answered' })] })).toBe(false);
});

const plan = (id: string, stage: PlanView['stage'], minute: number): PlanView => ({
  ...sample().plans[0]!,
  id,
  title: id,
  stage,
  steps: 4,
  stepsDone: 1,
  changedAt: new Date(2026, 0, 15, 12, minute).toISOString(),
});

test('newest_open_plan_stands_on_the_board', () => {
  const plans = [
    plan('older', 'waitsForYou', 1),
    plan('newest', 'approved', 3),
    plan('returned', 'returned', 2),
    plan('finished', 'finished', 4),
    plan('replaced', 'replaced', 5),
  ];

  expect(state({ plans }).plan).toEqual({ title: 'newest', steps: 4, done: 1 });
});

test('no_plan_leaves_the_board_empty', () => {
  expect(state({ plans: [plan('finished', 'finished', 4)] }).plan).toBeNull();
});

test('yesterday_does_not_count_as_today', () => {
  const done = sample().orders[8]!;
  const at = (id: string, date: Date, over: object = {}) => ({
    ...done,
    id,
    changedAt: date.toISOString(),
    ...over,
  });
  const orders = [
    at('midnight', new Date(2026, 0, 15, 0, 0)),
    at('checked', new Date(2026, 0, 15, 9, 0), { state: 'checkedOff' }),
    at('yesterday', new Date(2026, 0, 14, 23, 59)),
    at('part', new Date(2026, 0, 15, 9, 0), { parentId: 'midnight' }),
    at('running', new Date(2026, 0, 15, 9, 0), { state: 'running' }),
  ];

  expect(state({ orders }).doneToday).toBe(2);
});

test('needs_you_counts_each_thing_once', () => {
  const needs = state({
    ...quiet,
    questions: [
      open({ orderId: 'order', blocking: false }),
      open({ id: 'loose', orderId: null }),
      open({ id: 'old', orderId: 'other', state: 'closed' }),
    ],
    approvals: [asked({ orderId: 'order' }), asked({ id: 'second', orderId: 'order' })],
    plans: [plan('waits', 'waitsForYou', 1), plan('runs', 'approved', 2)],
  });

  expect(needs.needsYou).toBe(3);
});

test('sample_company_fits', () => {
  const shown = state();
  const name = (id: string | null) => shown.people.find((person) => person.id === id)?.name;

  expect(shown.people).toHaveLength(8);
  expect(shown.people.filter((person) => person.hand).map((person) => person.name)).toEqual([
    'Timo Krug',
  ]);
  expect(
    shown.people
      .filter((person) => person.partner)
      .map((person) => [person.name, name(person.partner)]),
  ).toEqual([
    ['Paul Ebner', 'Jonas Weidt'],
    ['Mira Stein', 'Jonas Weidt'],
  ]);
  expect(shown.plan).toEqual({ title: 'Alte Dateien aufräumen', steps: 2, done: 0 });
  expect(shown.doneToday).toBe(1);
  expect(shown.needsYou).toBe(3);
});

afterEach(() => vi.useRealTimers());

const changes = (of: object): LiveChange[] =>
  Object.entries(of as Record<string, unknown[]>).map(([name, items]) => ({
    name,
    items,
    removed: [],
  }));

function connected() {
  vi.useFakeTimers({ now });
  const source = new ScriptedSource();
  const live = new Live();
  live.start(source);
  const updates: OfficeState[] = [];
  const told: OfficeMoment[] = [];
  const office = {
    update: (next: OfficeState) => updates.push(next),
    tell: (moment: OfficeMoment) => told.push(moment),
  } as unknown as Office;
  const disconnect = new OfficeFeed(live, () => new Date()).connect(office);
  let seq = 0;
  const send = (of: object, fresh = false) => {
    source.last.batch({ epoch: 'first', seq: ++seq, fresh, changes: changes(of) });
    flushSync();
  };
  const shown = () => updates.at(-1)!;
  return { send, updates, told, shown, disconnect, stop: () => live.stop() };
}

const moment = (id: number, ago: number, over: Partial<MomentView> = {}): MomentView => ({
  id,
  at: new Date(Date.now() - ago).toISOString(),
  kind: 'message',
  personId: 'one',
  toPersonId: 'two',
  ...over,
});

test('one_batch_is_one_update', () => {
  const { send, updates, disconnect, stop } = connected();
  flushSync();
  expect(updates).toEqual([]);

  send(sample(), true);
  expect(updates).toHaveLength(1);
  expect(updates[0]).toEqual(state());

  send({ people: [worker()], questions: [open()], orders: [] });
  expect(updates).toHaveLength(2);

  disconnect();
  send({ people: [{ ...worker(), id: 'late' }] });
  expect(updates).toHaveLength(2);
  stop();
});

test('moments_become_what_the_office_knows', () => {
  const { send, told, stop } = connected();
  send(sample(), true);

  send({
    moments: [
      moment(1, 0),
      moment(2, 0, { toPersonId: null }),
      moment(3, 0, { kind: 'passed', toPersonId: null }),
      moment(4, 0, { kind: 'failed', toPersonId: null }),
      moment(5, 10_001),
    ],
  });
  vi.advanceTimersByTime(20_000);
  send({ moments: [moment(6, 10_000)] });

  expect(told).toEqual([
    { kind: 'message', from: 'one', to: 'two' },
    { kind: 'message', from: 'one', to: ceoId },
    { kind: 'result', person: 'one', good: true },
    { kind: 'result', person: 'one', good: false },
    { kind: 'message', from: 'one', to: 'two' },
  ]);
  stop();
});

test('fresh_start_sends_no_old_messages', () => {
  const { send, told, stop } = connected();
  send(sample(), true);
  vi.advanceTimersByTime(60_000);

  send({ ...sample(), moments: [moment(1, 3000)] }, true);
  send({ moments: [moment(2, 3000)] });
  expect(told).toEqual([]);

  send({ moments: [moment(3, 0)] });
  expect(told).toHaveLength(1);
  stop();
});

const alarm = (open: boolean) => [{ ...sample().alarm[0]!, open }];
const resting = (shown: OfficeState) =>
  shown.people.every((person) => person.activity === 'waiting' && !person.hand);

test('alarm_lets_everybody_rest', () => {
  const { send, shown, stop } = connected();
  send(sample(), true);

  send({ alarm: alarm(true) });
  expect(resting(shown())).toBe(true);
  expect(shown().needsYou).toBe(3);

  send({ alarm: alarm(false) });
  expect(shown()).toEqual(state());
  stop();
});

test('lost_database_keeps_the_last_state', () => {
  const { send, shown, stop } = connected();
  send(sample(), true);
  const phase = (name: string) => [{ ...sample().host[0]!, phase: name }];

  send({ host: phase('noDatabase') }, true);
  expect(shown().people).toHaveLength(8);
  expect(shown().doneToday).toBe(1);
  expect(resting(shown())).toBe(true);

  send({ ...sample(), host: phase('ready') }, true);
  expect(shown()).toEqual(state());
  stop();
});

test('sample_moments_play_one_by_one', async () => {
  vi.useFakeTimers();
  const live = new Live();
  const heard: MomentView[] = [];
  live.onFlow('moments', (items) => heard.push(...items));
  live.start(sampleSource());

  await vi.advanceTimersByTimeAsync(0);
  expect(heard).toHaveLength(1);
  vi.advanceTimersByTime(4000);
  expect(heard).toHaveLength(2);
  expect(heard[1]!.at).toBe(new Date().toISOString());

  live.stop();
  vi.advanceTimersByTime(60_000);
  expect(heard).toHaveLength(2);
  expect(live.status).toBe('live');
});

test('team_reaches_the_office', () => {
  const view = { ...worker(), team: 'Qualität' };

  expect(state({ ...quiet, people: [view] }).people[0]!.team).toBe('Qualität');
});
