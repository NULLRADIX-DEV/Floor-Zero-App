import {
  answers,
  branches,
  type Flows,
  type Records,
  type Sections,
  type Answers,
} from './answers';
import { officeMoments, officeSections } from './office';
import type {
  AccountView,
  ActivityKind,
  ApprovalState,
  ApprovalView,
  ChatEntry,
  ChatEntryKind,
  ChatSender,
  ChatView,
  LogGroup,
  LogLine,
  MemoryList,
  OrderView,
  PersonView,
  PlanDetail,
  PlanStage,
  PlanStepView,
  PlanView,
  PreviewKind,
  PreviewView,
  ProjectView,
  QuestionState,
  QuestionView,
  SettingsView,
  StandingView,
  WorkState,
} from '../api/types.gen';

export interface Company {
  sections: Sections;
  flows: Flows;
  calls: Answers;
}

const at = (hour: number, minute: number, daysAgo = 0) =>
  new Date(2026, 0, 15 - daysAgo, hour, minute).toISOString();

export const clock = at(14, 24);

const device = 'Büro-PC';
const otherDevice = 'Laptop';

const id = (group: number, number: number) =>
  `00000000-0000-4000-80${String(group).padStart(2, '0')}-${String(number).padStart(12, '0')}`;
const personId = (number: number) => id(1, number);
const topicId = (number: number) => id(2, number);
const orderId = (number: number) => id(3, number);
const planId = (number: number) => id(4, number);
const projectId = (number: number) => id(5, number);

const [helena, ruben, kai, jonas, nadja, timo, paul, mira] = [1, 2, 3, 4, 5, 6, 7, 8].map(
  personId,
) as [string, string, string, string, string, string, string, string];
const [csv, manual, cleanup] = [1, 2, 3].map(topicId) as [string, string, string];
const [shop, docs] = [1, 2].map(projectId) as [string, string];

function person(
  id: string,
  role: string,
  name: string,
  title: string,
  team: string,
  activity: ActivityKind = 'free',
  doing = 'Ist frei',
  orderNumber: number | null = null,
): PersonView {
  const order = orderNumber === null ? null : orderId(orderNumber);
  return {
    id,
    role,
    name,
    title,
    team,
    activity,
    doing,
    since: at(13, 50),
    orderId: order,
    orderNumber,
  };
}

const team = (): PersonView[] => [
  person(helena, 'cto', 'Helena Voss', 'CTO', 'Leitung'),
  person(ruben, 'dev-manager', 'Ruben Thaler', 'Manager Entwicklung', 'Entwicklung'),
  person(kai, 'allrounder', 'Kai Nowak', 'Allrounder', 'Entwicklung'),
  person(jonas, 'backend', 'Jonas Weidt', 'Backend', 'Entwicklung'),
  person(nadja, 'frontend', 'Nadja Roth', 'Frontend', 'Entwicklung'),
  person(timo, 'devops', 'Timo Krug', 'Server und DevOps', 'Entwicklung'),
  person(paul, 'tester', 'Paul Ebner', 'Tester', 'Qualität'),
  person(mira, 'logic-reviewer', 'Mira Stein', 'Logik-Review', 'Qualität'),
];

const busy: Record<string, [ActivityKind, string, number | null]> = {
  [helena]: ['talking', 'Bespricht mit dir den nächsten Schritt', null],
  [ruben]: ['planning', 'Plant die neue Anleitung', null],
  [kai]: ['writing', 'Ändert summe.cs', 2],
  [jonas]: ['running', 'Lässt die Tests laufen', 1],
  [nadja]: ['searching', 'Sucht in der Anleitung', 3],
  [timo]: ['waiting', 'Wartet auf deine Zustimmung', 3],
  [paul]: ['reviewing', 'Prüft die Änderung von Jonas', 4],
};

const people = (): PersonView[] =>
  team().map((view) => {
    const now = busy[view.id];
    return now ? person(view.id, view.role, view.name, view.title, view.team, ...now) : view;
  });

function order(
  number: number,
  title: string,
  state: WorkState,
  chatId: string,
  personId: string,
  reason: string | null = null,
  projectId: string | null = shop,
): OrderView {
  return {
    id: orderId(number),
    number,
    chatId,
    title,
    state,
    reason,
    personId,
    projectId,
    parentId: null,
    isTodo: true,
    urgent: number === 2,
    changedAt: at(13, number, state === 'checkedOff' ? 2 : 0),
    proof: state === 'done' || state === 'checkedOff' ? 'Alle Tests sind grün.' : null,
    costUsd: number / 10,
    device,
  };
}

const orders = (): OrderView[] => [
  order(1, 'Tests für die Summe schreiben', 'running', csv, jonas),
  order(2, 'Summe einer CSV-Spalte ausgeben', 'running', csv, kai),
  order(3, 'Alte Dateien aufräumen', 'needsYou', cleanup, timo),
  order(4, 'Semikolon als Trennzeichen erlauben', 'inReview', csv, jonas),
  order(
    5,
    'Inhaltsverzeichnis erzeugen',
    'parked',
    manual,
    nadja,
    'Das Konto ist voll, weiter um 16:00',
    docs,
  ),
  order(
    6,
    'Beispiele in die Anleitung setzen',
    'parked',
    manual,
    nadja,
    'Das Projekt pausiert',
    docs,
  ),
  order(7, 'Fehlermeldungen übersetzen', 'parked', csv, kai, 'Etwas Dringendes geht vor'),
  order(
    8,
    'Alte Vorlage einlesen',
    'parked',
    cleanup,
    jonas,
    'Kommt nicht weiter, Helena weiß Bescheid',
  ),
  order(9, 'Hilfetext ergänzen', 'done', csv, kai),
  order(10, 'Leere Zeilen überspringen', 'checkedOff', csv, kai),
  order(11, 'Ausgabe als Tabelle', 'cancelled', csv, kai),
  order(12, 'Große Dateien zeilenweise lesen', 'waiting', csv, jonas),
];

function chat(
  entries: ChatEntry[],
  id: string,
  number: number | null,
  title: string,
  personId: string,
  flags: Partial<Pick<ChatView, 'unread' | 'writing' | 'planPending'>> = {},
  projectIds: string[] = [shop],
): ChatView {
  const kind = number === null ? 'person' : 'topic';
  const last = entries.filter((entry) => entry.chatId === id).at(-1)!;
  const shown = { unread: false, writing: false, planPending: false, ...flags };
  return {
    id,
    kind,
    number,
    title,
    personId,
    lastText: last.text,
    lastAt: last.at,
    ...shown,
    projectIds,
  };
}

const chats = (entries: ChatEntry[]): ChatView[] => [
  chat(entries, csv, 1, 'Summe einer CSV-Spalte', helena, { writing: true }),
  chat(entries, manual, 2, 'Anleitung neu gliedern', helena, { unread: true, planPending: true }, [
    docs,
  ]),
  chat(entries, cleanup, 3, 'Alte Dateien aufräumen', helena, { unread: true }),
  chat(entries, kai, null, 'Kai Nowak', kai),
];

const orderIn = (chatId: string) => orderId(chatId === csv ? 2 : 3);

function question(
  number: number,
  state: QuestionState,
  chatId: string,
  personId: string,
  text: string,
  answer: string | null,
): QuestionView {
  return {
    id: id(6, number),
    number,
    chatId,
    orderId: orderIn(chatId),
    personId,
    text,
    options: ['Ja', 'Nein'],
    blocking: state === 'open',
    state,
    answer,
    askedAt: at(13, 40 + number),
  };
}

const questions = (): QuestionView[] => [
  question(1, 'open', cleanup, timo, 'Sollen die alten Berichte auch weg?', null),
  question(2, 'answered', csv, kai, 'Soll die Summe zwei Nachkommastellen haben?', 'Ja'),
  question(3, 'closed', csv, kai, 'Soll die Kopfzeile mitzählen?', null),
];

function approval(
  number: number,
  state: ApprovalState,
  chatId: string,
  reason: string,
  call: string,
  lasting: ApprovalView['lasting'] = [],
): ApprovalView {
  return {
    id: id(7, number),
    chatId,
    orderId: orderIn(chatId),
    personId: timo,
    reason,
    folder: 'C:\\work\\shop',
    call,
    lasting,
    state,
    askedAt: at(13, 50 + number),
    decidedAt: state === 'open' || state === 'lapsed' ? null : at(14, number),
  };
}

const approvals = (): ApprovalView[] => [
  approval(
    1,
    'open',
    cleanup,
    'Der alte Ordner soll gelöscht werden.',
    'Remove-Item -Recurse C:\\work\\shop\\old',
  ),
  approval(
    2,
    'open',
    csv,
    'Das Paket soll gebaut und geprüft werden.',
    'dotnet pack; .\\check.ps1',
    [
      { name: 'dotnet pack', oneFile: false, changed: false },
      { name: 'check.ps1', oneFile: true, changed: true },
    ],
  ),
  approval(3, 'granted', csv, 'Die Pakete sollen geladen werden.', 'dotnet restore'),
  approval(
    4,
    'refused',
    cleanup,
    'Alle Berichte sollen gelöscht werden.',
    'Remove-Item -Recurse C:\\work\\shop\\reports',
  ),
  approval(5, 'used', csv, 'Die Ausgabe soll neu erzeugt werden.', 'dotnet run'),
  approval(6, 'lapsed', csv, 'Ein Werkzeug soll nachgeladen werden.', 'dotnet tool restore'),
];

function plan(
  number: number,
  stage: PlanStage,
  chatId: string,
  topic: number,
  title: string,
  version: number,
  steps: number,
  stepsDone: number,
): PlanView {
  const projectIds = [chatId === manual ? docs : shop];
  return {
    id: planId(number),
    number: topic,
    chatId,
    projectIds,
    title,
    version,
    stage,
    steps,
    stepsDone,
    changedAt: at(12, number),
  };
}

const plans = (): PlanView[] => [
  plan(1, 'approved', csv, 1, 'Summe einer CSV-Spalte', 1, 3, 1),
  plan(2, 'waitsForYou', manual, 2, 'Anleitung neu gliedern', 2, 2, 0),
  plan(3, 'replaced', manual, 2, 'Anleitung neu gliedern', 1, 2, 0),
  plan(4, 'returned', cleanup, 3, 'Alte Dateien aufräumen', 1, 2, 0),
  plan(5, 'finished', csv, 1, 'Leere Zeilen überspringen', 1, 1, 1),
];

const step = (
  position: number,
  text: string,
  personId: string,
  state: WorkState | null = null,
  deviation: string | null = null,
): PlanStepView => ({ position, text, personId, state, deviation });

function planDetail(view: PlanView): PlanDetail {
  const steps =
    view.id === planId(1)
      ? [
          step(1, 'Eingabedatei lesen', kai, 'done'),
          step(
            2,
            'Spalte addieren',
            kai,
            'running',
            'Die Datei nutzt Semikolon statt Komma. Kai liest beides.',
          ),
          step(3, 'Ergebnis ausgeben und prüfen', paul, 'waiting'),
        ]
      : Array.from({ length: view.steps }, (_, index) =>
          step(
            index + 1,
            `Teil ${index + 1} umsetzen`,
            nadja,
            view.stage === 'finished' ? 'done' : null,
          ),
        );
  const comments =
    view.stage === 'returned'
      ? [{ block: 1, quote: 'Alles löschen', text: 'Die Berichte bleiben.', at: at(12, 30) }]
      : [];
  return {
    plan: view,
    markdown: `## ${view.title}\n\n${steps.map((s) => `${s.position}. ${s.text}`).join('\n')}`,
    steps,
    comments,
  };
}

function preview(
  number: number,
  kind: PreviewKind,
  title: string,
  bytes: number,
  here = true,
): PreviewView {
  return { id: id(8, number), title, kind, device: here ? device : otherDevice, here, bytes };
}

const previews = [
  preview(1, 'picture', 'ergebnis.png', 48_000),
  preview(2, 'video', 'ablauf.mp4', 2_400_000),
  preview(3, 'page', 'Testseite des Shops', 12_000),
  preview(4, 'text', 'summe.txt', 120),
  preview(5, 'file', 'bericht.zip', 310_000, false),
];

function entry(
  number: number,
  chatId: string,
  sender: ChatSender,
  text: string,
  personId: string | null = null,
  card: Partial<Pick<ChatEntry, 'question' | 'approval' | 'plan' | 'preview'>> = {},
): ChatEntry {
  const kind: ChatEntryKind = card.question
    ? 'question'
    : card.approval
      ? 'approval'
      : card.plan
        ? 'plan'
        : card.preview
          ? 'preview'
          : 'text';
  const cards = { question: null, approval: null, plan: null, preview: null, ...card };
  return {
    id: `entry-${number}`,
    chatId,
    at: at(13, number),
    kind,
    sender,
    personId,
    text,
    read: true,
    ...cards,
  };
}

function chatEntries(): ChatEntry[] {
  const [open, answered, closed] = questions() as [QuestionView, QuestionView, QuestionView];
  const cards = approvals();
  const versions = plans();
  return [
    entry(1, csv, 'ceo', 'Gib mir die Summe einer CSV-Spalte aus.'),
    entry(2, csv, 'person', 'Mache ich. Kai übernimmt, Paul prüft.', helena),
    entry(3, csv, 'system', 'Kai hat den Auftrag übernommen.'),
    ...versions.map((view, index) =>
      entry(4 + index, view.chatId, 'person', 'Hier ist der Plan.', helena, { plan: view }),
    ),
    entry(10, csv, 'person', answered.text, kai, { question: answered }),
    entry(11, csv, 'person', closed.text, kai, { question: closed }),
    entry(12, cleanup, 'person', open.text, timo, { question: open }),
    ...cards.map((card, index) =>
      entry(13 + index, card.chatId!, 'person', card.reason, timo, { approval: card }),
    ),
    ...previews.map((view, index) =>
      entry(20 + index, csv, 'person', view.title, kai, { preview: view }),
    ),
    { ...entry(26, kai, 'ceo', 'Nimm Semikolon statt Komma.'), read: false },
    entry(27, cleanup, 'person', 'Darf Timo den alten Ordner löschen?', helena),
  ];
}

const project = (id: string, name: string, paused: boolean, open: OrderView[]): ProjectView => ({
  id,
  name,
  remote: `https://example.org/${name}.git`,
  paused,
  here: true,
  openOrders: open.filter(
    (o) => o.projectId === id && !['done', 'checkedOff', 'cancelled'].includes(o.state),
  ).length,
  lastChange: at(11, 30),
});

function account(
  number: number,
  name: string,
  fiveHours: number,
  week: number,
  running: number,
  maxParallel: number | null,
): AccountView {
  return {
    id: id(9, number),
    name,
    stage: 'ready',
    reason: null,
    windows: [
      { name: '5 Stunden', used: fiveHours, resetsAt: at(16, 0) },
      { name: 'Woche', used: week, resetsAt: at(9, 0, -4) },
    ],
    running,
    maxParallel,
    freeAt: null,
    warns: false,
    forecast: null,
    signInCommand: 'claude auth login',
  };
}

function line(
  number: number,
  personId: string | null,
  group: LogGroup,
  activity: ActivityKind,
  text: string,
): LogLine {
  const who = team().find((p) => p.id === personId)?.name ?? 'Du';
  return {
    id: number,
    at: at(13, number),
    personId,
    who,
    group,
    activity,
    text,
    orderNumber: personId ? 2 : null,
  };
}

const logLines = (): LogLine[] => [
  line(1, null, 'messages', 'talking', 'An Helena: Gib mir die Summe einer CSV-Spalte aus.'),
  line(2, helena, 'messages', 'talking', 'An Kai: Bitte übernehmen'),
  line(3, kai, 'work', 'searching', 'Liest zahlen.csv'),
  line(4, kai, 'work', 'thinking', 'Überlegt'),
  line(5, kai, 'work', 'writing', 'Ändert summe.cs'),
  line(6, kai, 'details', 'running', 'Führt dotnet build aus'),
  line(7, kai, 'archive', 'writing', 'Sichert den Stand'),
  line(8, null, 'decisions', 'waiting', 'Erlaubt: dotnet restore'),
  line(9, timo, 'trouble', 'waiting', 'Der Befehl wurde nicht ausgeführt'),
];

const settings = (): SettingsView => ({
  person: { name: 'Ada', mail: 'ada@example.org' },
  projects: {
    folders: ['C:\\work\\shop'],
    owners: ['acme'],
    released: [],
    blocked: ['acme/blocked'],
    blockedWords: ['blocked'],
  },
  company: { topicBudgetUsd: 5 },
  database: {
    server: 'db.example.org',
    port: 3306,
    name: 'floorzero',
    user: 'floorzero',
    hasPassword: true,
  },
  device: { name: device, houseRules: null, warnAt: 80 },
  tools: {
    taken: ['Dokumentensuche'],
    leftOut: [{ name: 'Kalender', reason: 'Braucht eine eigene Anmeldung.' }],
  },
  hasApiKey: false,
});

const memory = (): MemoryList['entries'] =>
  branches.map((b, index) => ({
    id: id(10, index + 1),
    branch: b.branch,
    branchTitle: b.title,
    title: ['Sprache', 'Trennzeichen', 'Tests', 'Arbeitsweise'][index]!,
    text: [
      'Texte für den CEO sind deutsch.',
      'CSV-Dateien nutzen Semikolon.',
      'Vor jeder Übernahme laufen alle Tests.',
      'Kai fragt früh nach.',
    ][index]!,
    source: 'Aus einem Gespräch',
    changedAt: at(10, index, 1),
  }));

const company = (records: Records): Company => ({
  sections: records.sections,
  flows: records.flows,
  calls: answers(records),
});

const host = (): Sections['host'] => [
  {
    id: 'host',
    phase: 'ready',
    message: '',
    since: at(8, 0),
    device,
    motion: true,
    needsApply: false,
  },
];

const alarm = (): Sections['alarm'] => [{ id: 'alarm', open: false, since: null, unsaved: [] }];

export function sampleCompany(): Company {
  const open = orders();
  const talk = chatEntries();
  return company({
    sections: {
      host: host(),
      people: people(),
      chats: chats(talk),
      orders: open,
      questions: questions(),
      approvals: approvals(),
      plans: plans(),
      projects: [project(shop, 'acme/shop', false, open), project(docs, 'acme/docs', true, open)],
      accounts: [account(1, 'Konto 1', 0.72, 0.41, 4, 4)],
      alarm: alarm(),
      ...officeSections(team()),
    },
    flows: { chat: talk, log: logLines(), moments: officeMoments(team(), clock) },
    memory: memory(),
    standing: [{ id: id(12, 1), name: 'dotnet test', since: at(9, 0, 3) }],
    settings: settings(),
    planDetails: plans().map(planDetail),
    lastPreviews: { [shop]: previews[2]! },
    clock,
  });
}

// Set up, but nothing has happened yet
export function emptyCompany(): Company {
  return company({
    sections: {
      host: host(),
      people: team(),
      chats: [],
      orders: [],
      questions: [],
      approvals: [],
      plans: [],
      projects: [],
      accounts: [],
      alarm: alarm(),
      ...officeSections(team()),
    },
    flows: { chat: [], log: [], moments: [] },
    memory: [],
    standing: [],
    settings: {
      ...settings(),
      projects: { folders: [], owners: [], released: [], blocked: [], blockedWords: null },
    },
    planDetails: [],
    lastPreviews: {},
    clock,
  });
}
