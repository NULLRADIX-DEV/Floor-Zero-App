import { CallProblem } from '../api/call';
import type {
  ChatEntry,
  AppCalls,
  LiveFlows,
  LiveSections,
  MemoryList,
  PlanDetail,
  PreviewView,
  SettingsView,
  StandingView,
} from '../api/types.gen';

export type Sections = { [N in keyof LiveSections]: LiveSections[N][] };
export type Flows = { [N in keyof LiveFlows]: LiveFlows[N][] };
export type Answers = {
  [N in keyof AppCalls]: (request: AppCalls[N]['request']) => AppCalls[N]['answer'];
};

export interface Records {
  sections: Sections;
  flows: Flows;
  memory: MemoryList['entries'];
  standing: StandingView[];
  settings: SettingsView;
  planDetails: PlanDetail[];
  lastPreviews: Record<string, PreviewView>;
  clock: string;
}

export const branches: MemoryList['branches'] = [
  { branch: 'firm', title: 'Firma' },
  { branch: 'project:acme/shop', title: 'acme/shop' },
  { branch: 'team:Entwicklung', title: 'Entwicklung' },
  { branch: 'person:Kai Nowak', title: 'Kai Nowak' },
];

const newTopic = '00000000-0000-4000-8002-000000000099';

function found<T>(value: T | undefined): T {
  if (value === undefined) throw new CallProblem('refused', 'Das gibt es nicht mehr.');
  return value;
}

const done = () => ({});
const saved = () => ({ problems: [] });

export function answers({
  sections,
  flows,
  memory,
  standing,
  settings,
  planDetails,
  lastPreviews,
  clock,
}: Records): Answers {
  const connected = () => ({
    problems: [],
    reachable: true,
    tablesReady: true,
    saved: true,
    message: 'Verbunden.',
    companies: [{ id: '00000000-0000-4000-8011-000000000001', name: 'Acme' }],
  });
  const teamOf = (personId: string | null) => sections.people.find((p) => p.id === personId)?.team;
  const spent = (label: string, costUsd: number) => ({ label, costUsd });
  // what was written here stays in its talk
  const written: ChatEntry[] = [];
  return {
    'log.page': ({ before, group, personId, team, details }) => ({
      lines: flows.log
        .filter(
          (l) =>
            (before === null || l.id < before) &&
            (group === null || l.group === group) &&
            (personId === null || l.personId === personId) &&
            (team === null || teamOf(l.personId) === team) &&
            (details || group === 'details' || l.group !== 'details'),
        )
        .reverse(),
      more: false,
    }),
    'log.entry': (request) => {
      const view = found(flows.log.find((l) => l.id === request.id));
      return {
        line: view,
        text: view.text,
        detail: view.group === 'work' ? 'summe.cs, Zeile 12 bis 18' : null,
      };
    },
    'chat.page': ({ chatId, before }) => {
      const all = [...flows.chat, ...written].filter((e) => e.chatId === chatId);
      const end = before === null ? all.length : all.findIndex((e) => e.id === before);
      return { entries: all.slice(0, Math.max(end, 0)), more: false };
    },
    'chat.say': (request) => {
      const chatId = request.chatId ?? newTopic;
      const card = { question: null, approval: null, plan: null, preview: null };
      const sent = {
        kind: 'text' as const,
        sender: 'ceo' as const,
        personId: null,
        text: request.text,
        read: false,
        ...card,
      };
      const entry = { ...sent, id: request.id, chatId, at: new Date().toISOString() };
      written.push(entry);
      return { chatId, entry };
    },
    'chat.read': done,
    'questions.answer': done,
    'approvals.decide': done,
    'approvals.standing': () => ({ items: standing }),
    'approvals.revoke': done,
    'orders.check': done,
    'orders.cancel': done,
    'orders.urgent': done,
    'alarm.raise': done,
    'alarm.release': done,
    'plans.get': (request) =>
      found(planDetails.find((detail) => detail.plan.id === request.planId)),
    'plans.comment': done,
    'plans.decide': done,
    'projects.get': (request) => {
      const view = found(sections.projects.find((p) => p.id === request.projectId));
      return {
        project: view,
        delivery: { workflow: 'release.yml', environment: 'Test', afterEveryChange: false },
        lastChanges: sections.orders
          .filter(
            (o) => o.projectId === view.id && (o.state === 'done' || o.state === 'checkedOff'),
          )
          .map((o) => ({ orderNumber: o.number, title: o.title, at: o.changedAt })),
        lastPreview: lastPreviews[view.id] ?? null,
      };
    },
    'projects.save': saved,
    'projects.pause': done,
    'previews.open': () => ({ url: 'about:blank' }),
    'memory.search': ({ words, branch }) => ({
      branches,
      entries: memory.filter(
        (m) =>
          (branch === null || m.branch === branch) &&
          `${m.title} ${m.text}`.toLowerCase().includes(words.toLowerCase()),
      ),
    }),
    'memory.save': done,
    'memory.delete': done,
    'usage.overview': () => ({
      totalUsd: sections.orders.reduce((sum, o) => sum + o.costUsd, 0),
      orders: sections.orders.map((o) => spent(o.title, o.costUsd)),
    }),
    'settings.get': () => settings,
    'settings.save': saved,
    'settings.connect': connected,
    'settings.prepare': connected,
    'settings.apply': done,
    'settings.motion': done,
    'accounts.save': saved,
    'apiKey.set': done,
    'apiKey.remove': done,
    'profile.sync': () => settings.tools,
    'figures.save': done,
    'office.save': done,
  };
}
