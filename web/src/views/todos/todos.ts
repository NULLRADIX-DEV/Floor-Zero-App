import type { Live } from '../../api/live.svelte';
import type { OrderView, WorkState } from '../../api/types.gen';
import { readable } from '../../parts/readable';

export interface Todo {
  id: string;
  chatId: string | null;
  personId: string | null; // null: the person of the chat
  title: string;
  state: string;
  reason: string | null;
  since: string;
  order: OrderView | null;
  parts: readonly OrderView[];
}

export interface Todos {
  needsYou: Todo[];
  running: Todo[];
  done: Todo[];
  checked: Todo[];
}

export const stateWords: Record<WorkState, string> = {
  waiting: 'Wartet',
  running: 'Läuft',
  needsYou: 'Braucht dich',
  inReview: 'In Prüfung',
  parked: 'Geparkt',
  done: 'Fertig',
  checkedOff: 'Abgehakt',
  cancelled: 'Abgebrochen',
};

const oldestFirst = (one: Todo, other: Todo) => one.since.localeCompare(other.since);
const newestFirst = (one: Todo, other: Todo) => oldestFirst(other, one);

function ofOrder(order: OrderView, all: readonly OrderView[]): Todo {
  const { id, chatId, personId, title, state, reason, changedAt } = order;
  return {
    id,
    chatId,
    personId,
    title,
    state: stateWords[state],
    reason,
    since: changedAt,
    order,
    parts: all
      .filter((part) => part.parentId === id && part.state !== 'cancelled')
      .sort((one, other) => one.number - other.number),
  };
}

const asked = (todo: Omit<Todo, 'reason' | 'order' | 'parts'>): Todo => ({
  ...todo,
  reason: null,
  order: null,
  parts: [],
});

// ticked: shown as checked off before the host has said so
export function sortTodos(live: Pick<Live, 'section'>, ticked?: ReadonlySet<string>): Todos {
  const all = [...live.section('orders').values()];
  const orders = all
    .filter((order) => order.isTodo)
    .map((order) =>
      order.state === 'done' && ticked?.has(order.id)
        ? { ...order, state: 'checkedOff' as const }
        : order,
    );
  const inState = (...states: WorkState[]) =>
    orders.filter((order) => states.includes(order.state)).map((order) => ofOrder(order, all));

  const questions = [...live.section('questions').values()].filter(({ state }) => state === 'open');
  const approvals = [...live.section('approvals').values()].filter(({ state }) => state === 'open');
  const plans = [...live.section('plans').values()].filter(({ stage }) => stage === 'waitsForYou');

  const covered = new Set([...questions, ...approvals].map(({ orderId }) => orderId));
  const blocking = new Set(questions.filter(({ blocking }) => blocking).map(({ id }) => id));

  const needsYou = [
    ...questions.map((question) =>
      asked({ ...question, title: question.text, state: 'Frage', since: question.askedAt }),
    ),
    ...approvals.map((approval) =>
      asked({
        ...approval,
        title: readable(approval.reason),
        state: 'Zustimmung',
        since: approval.askedAt,
      }),
    ),
    ...plans.map((plan) =>
      asked({ ...plan, personId: null, state: 'Plan', since: plan.changedAt }),
    ),
    ...inState('needsYou').filter(({ id }) => !covered.has(id)),
  ].sort(
    (one, other) =>
      Number(blocking.has(other.id)) - Number(blocking.has(one.id)) || oldestFirst(one, other),
  );

  return {
    needsYou,
    running: inState('running', 'inReview', 'waiting', 'parked').sort(
      (one, other) =>
        Number(other.order!.urgent) - Number(one.order!.urgent) || oldestFirst(one, other),
    ),
    done: inState('done').sort(oldestFirst),
    checked: inState('checkedOff').sort(newestFirst),
  };
}
