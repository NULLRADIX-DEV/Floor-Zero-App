import { untrack } from 'svelte';
import { live } from '../api/live.svelte';
import type { SayRequest } from '../api/types.gen';
import { copies, fly } from '../motion/flights.svelte.js';
import { receive } from '../motion/receive';
import { flow } from '../motion/stream';
import { timing } from '../motion/timing';
import { outbox } from '../parts/outbox.svelte';
import { readable } from '../parts/readable';
import { trackOf } from './places.svelte';
import { newsBetween, type News, type Picture } from './news';
import { rules, type Rule, type Spot } from './rules';
import { endOf, type End, type Subject } from './spots';

interface Journey {
  key: string;
  rule: Rule;
  subject: Subject;
  from: DOMRect;
  text: string;
  patience: number; // for the goal to show up
  after: number;
}

// what waited while the window was hidden is never told later
let hiddenAt = -Infinity;
const noteHidden = () => {
  if (document.hidden) hiddenAt = performance.now();
};
const wasHidden = (since: number) => document.hidden || hiddenAt >= since;

function frames(isDone: (age: number) => boolean): void {
  const start = performance.now();
  requestAnimationFrame(function step() {
    if (!wasHidden(start) && !isDone(performance.now() - start)) requestAnimationFrame(step);
  });
}

const firstSeen = (ends: readonly End[]) => ends.find((end) => end.seen());

function set(off: { end: End; journey: Journey; isTurn?: boolean }): () => void {
  const { end, journey, isTurn } = off;
  const { from } = journey;
  const look = journey.rule.look as 'bubble' | 'card' | 'tick';
  const { key, text } = journey;
  // a long way back eases out of its start too
  const gentle = isTurn || look !== 'bubble';
  fly({ key, from, to: end.track, look, text, centred: end.isThing, gentle });
  const node = copies.has(journey.key) ? end.node?.() : undefined;
  // of a button only its number takes part
  const part = end.arrival === 'count' ? node?.querySelector('.count, .dot') : node;
  return part && end.arrival !== 'none' ? receive(part, end.arrival) : () => {};
}

const endsOf = (subject: Subject, spots: readonly Spot[] = []) =>
  spots.map((spot) => endOf(spot, subject));

const startOf = (rule: Rule, subject: Subject) =>
  firstSeen(endsOf(subject, rule.from))?.seen() ?? null;

function travel(journey: Journey): void {
  const { rule, subject, key } = journey;
  const goals = endsOf(subject, rule.to);

  frames((age) => {
    const waited = age - journey.after;
    if (waited < 0 || (!goals[0]!.seen() && waited < journey.patience)) return false;
    const goal = firstSeen(goals);
    if (goal) {
      follow({ goal, goals, journey });
      // the dots leave when two thirds of the flight are over, nobody waits
      if (copies.has(key)) flowOn(endsOf(subject, rule.then), goal, (timing().slow * 2) / 3);
    }
    return true;
  });
}

// a goal that goes away turns the copy to the next one
function follow(on: { goal: End; goals: End[]; journey: Journey }): void {
  const { goals, journey } = on;
  let goal = on.goal;
  let letGo = set({ end: goal, journey });

  frames(() => {
    if (!copies.has(journey.key)) return true;
    if (goal.track()) return false;
    const next = firstSeen(goals.slice(goals.indexOf(goal) + 1));
    if (!next) return true;
    letGo();
    goal = next;
    letGo = set({ end: goal, journey, isTurn: true });
    return false;
  });
}

function flowOn(ends: readonly End[], from: End, delay = 0): void {
  if (!ends.length) return;
  frames((age) => {
    if (age < delay) return false;
    const [start, goal] = [from.track(), firstSeen(ends)?.seen()];
    if (start && goal) flow({ from: start, to: goal });
    return true;
  });
}

const helena = () =>
  [...live.section('people').values()].find((person) => person.role === 'cto')?.id;

function said({ id, chatId, text }: SayRequest, taken: Promise<boolean>): void {
  if (!text || document.hidden || timing().slow === 0) return;
  const chat = chatId === null ? undefined : live.section('chats').get(chatId);
  const direct = chatId !== null && live.section('people').has(chatId) ? chatId : undefined;
  const cto = helena();
  const subject = { id, personId: chat?.personId ?? direct ?? cto, helena: cto };
  const left = performance.now();
  // the line is gone once the chat opens, so where it stood is kept
  const from = startOf(rules.sent, subject);

  void taken.then((isTaken) => {
    if (!isTaken || !from || wasHidden(left)) return;
    const [entry] = endsOf(subject, ['entry']);
    // what has stood in the chat all along stays there, only the dots leave
    if (performance.now() - left > timing().move && entry!.seen())
      return flowOn(endsOf(subject, rules.sent.then), entry!);
    travel({
      key: `sent:${id}`,
      rule: rules.sent,
      subject,
      from,
      text,
      // a new topic answers first and then loads
      patience: timing().slow * 2,
      after: 0,
    });
  });
}

function told({ trigger, id }: News, order: number): void {
  const asked = live.section('questions').get(id);
  const approval = live.section('approvals').get(id);
  const work = live.section('orders').get(id);
  const about = asked ?? approval ?? work;
  if (!about) return;
  const chat = about.chatId === null ? undefined : live.section('chats').get(about.chatId);
  const subject = { id, personId: about.personId ?? chat?.personId, helena: helena() };
  const from = startOf(rules[trigger], subject);
  if (!from) return;
  // a row of an open list first glides to its place
  const glides = trigger === 'done' && trackOf(`todo:${id}`);
  travel({
    key: `${trigger}:${id}`,
    rule: rules[trigger],
    subject,
    from,
    text: asked?.text ?? (approval ? readable(approval.reason) : work!.title),
    patience: glides ? timing().move * 1.5 : trigger === 'done' ? 0 : timing().quick,
    after: order * timing().quick,
  });
}

function picture(): Picture {
  const open = [
    ...live.section('questions').values(),
    ...live.section('approvals').values(),
  ].filter(({ state }) => state === 'open');
  return { orders: new Map(live.section('orders')), asks: new Set(open.map(({ id }) => id)) };
}

// compares the present with what was last seen, to be called while a component starts
export function watchJourneys(): void {
  let seen: Picture | undefined;
  let fresh = 0;
  let wasLive = false;
  const flown = new Set<string>();

  $effect(() => {
    const now = picture();
    const [round, status] = [live.fresh, live.status];
    untrack(() => {
      // nothing flies for what was missed or not watched
      const isWatched = seen && wasLive && round === fresh && !document.hidden;
      if (isWatched && timing().slow > 0)
        newsBetween(seen!, now)
          .filter(({ trigger, id }) => !flown.has(`${trigger}:${id}`))
          .forEach((news, order) => {
            flown.add(`${news.trigger}:${news.id}`);
            told(news, order);
          });
      [seen, fresh, wasLive] = [now, round, status === 'live'];
    });
  });

  $effect(() => {
    outbox.said = said;
    document.addEventListener('visibilitychange', noteHidden);
    return () => {
      outbox.said = undefined;
      document.removeEventListener('visibilitychange', noteHidden);
    };
  });
}
