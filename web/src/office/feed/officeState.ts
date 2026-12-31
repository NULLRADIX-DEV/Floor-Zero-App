import type {
  ApprovalView,
  FigureView,
  OrderView,
  PersonView,
  PlanView,
  QuestionView,
} from '../../api/types.gen';
import { standardLook } from '../figure/look';
import { ceoId, type OfficePerson, type OfficePlan, type OfficeState } from '../state';

export interface OfficeSections {
  people: ReadonlyMap<string, PersonView>;
  questions: ReadonlyMap<string, QuestionView>;
  approvals: ReadonlyMap<string, ApprovalView>;
  orders: ReadonlyMap<string, OrderView>;
  plans: ReadonlyMap<string, PlanView>;
  figures: ReadonlyMap<string, FigureView>;
}

const openOnes = <T extends { state: string }>(items: ReadonlyMap<string, T>): T[] =>
  [...items.values()].filter((item) => item.state === 'open');

function personOf(view: PersonView, figure: FigureView | undefined, hand: boolean): OfficePerson {
  const { id, name, role, title, team, activity, doing } = view;
  return {
    id,
    name,
    role,
    title,
    team,
    activity,
    doing,
    since: Date.parse(view.since),
    hand,
    partner: figure?.partnerId ?? null,
    look: figure?.look ?? standardLook(id, role),
  };
}

function boardPlan(plans: ReadonlyMap<string, PlanView>): OfficePlan | null {
  const [newest] = [...plans.values()]
    .filter(({ stage }) => stage === 'waitsForYou' || stage === 'returned' || stage === 'approved')
    .sort((a, b) => Date.parse(b.changedAt) - Date.parse(a.changedAt));
  return newest ? { title: newest.title, steps: newest.steps, done: newest.stepsDone } : null;
}

function doneSinceMidnight(orders: ReadonlyMap<string, OrderView>, now: Date): number {
  const midnight = new Date(now).setHours(0, 0, 0, 0);
  return [...orders.values()].filter(
    ({ parentId, state, changedAt }) =>
      parentId === null &&
      (state === 'done' || state === 'checkedOff') &&
      Date.parse(changedAt) >= midnight,
  ).length;
}

export function officeStateOf(sections: OfficeSections, now: Date): OfficeState {
  const questions = openOnes(sections.questions);
  const approvals = openOnes(sections.approvals);
  const hands = new Set(
    [...questions.filter((question) => question.blocking), ...approvals].map((one) => one.personId),
  );
  const waiting = [...sections.plans.values()].filter((plan) => plan.stage === 'waitsForYou');
  // several asks of one order are one thing to do
  const needs = new Set([
    ...[...questions, ...approvals].map((one) => one.orderId ?? one.id),
    ...waiting.map((plan) => plan.id),
  ]);
  return {
    people: [...sections.people.values()].map((view) =>
      personOf(view, sections.figures.get(view.id), hands.has(view.id)),
    ),
    ceo: sections.figures.get(ceoId)?.look ?? standardLook(ceoId, ceoId),
    plan: boardPlan(sections.plans),
    doneToday: doneSinceMidnight(sections.orders, now),
    needsYou: needs.size,
  };
}

export const atRest = (state: OfficeState): OfficeState => ({
  ...state,
  people: state.people.map((person) => ({ ...person, activity: 'waiting', hand: false })),
});
