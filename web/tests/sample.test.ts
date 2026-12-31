import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { resolveConfig } from 'vite';
import { expect, test } from 'vitest';
import { CallProblem } from '../src/api/call';
import { Live } from '../src/api/live.svelte';
import type { ChatEntry, LogLine } from '../src/api/types.gen';
import { clock, emptyCompany, sampleCompany } from '../src/sample/company';
import { brokenSource, sampleSource } from '../src/sample/sampleSource';

const types = readFileSync(join(import.meta.dirname, '../src/api/types.gen.ts'), 'utf8');

function namesOf(shape: string): string[] {
  const body = types.split(`export interface ${shape} {`)[1]!.split('\n}')[0]!;
  return [...body.matchAll(/^ {2}'?([\w.]+)'?:/gm)].map((match) => match[1]!);
}

const wordsOf = (type: string) =>
  [
    ...types
      .split(`export type ${type} =`)[1]!
      .split(';')[0]!
      .matchAll(/'(\w+)'/g),
  ].map((m) => m[1]!);
const distinct = (values: readonly string[]) => [...new Set(values)].sort();

test('sample_company_fills_every_section', () => {
  const company = sampleCompany();

  expect(distinct(Object.keys(company.sections))).toEqual(distinct(namesOf('LiveSections')));
  expect(distinct(Object.keys(company.flows))).toEqual(distinct(namesOf('LiveFlows')));
  expect(distinct(Object.keys(company.calls))).toEqual(distinct(namesOf('AppCalls')));
  for (const items of [...Object.values(company.sections), ...Object.values(company.flows)])
    expect(items.length).toBeGreaterThan(0);
});

test('sample_company_shows_every_state', () => {
  const { sections, flows } = sampleCompany();

  expect(sections.people.map((person) => person.name)).toHaveLength(8);
  expect(distinct(sections.projects.map((project) => project.name))).toEqual([
    'acme/docs',
    'acme/shop',
  ]);
  expect(distinct(sections.orders.map((order) => order.state))).toEqual(
    distinct(wordsOf('WorkState')),
  );
  expect(sections.orders.filter((order) => order.state === 'parked' && order.reason)).toHaveLength(
    4,
  );
  expect(distinct(sections.questions.map((question) => question.state))).toEqual(
    distinct(wordsOf('QuestionState')),
  );
  expect(distinct(sections.approvals.map((approval) => approval.state))).toEqual(
    distinct(wordsOf('ApprovalState')),
  );
  expect(distinct(sections.plans.map((plan) => plan.stage))).toEqual(
    distinct(wordsOf('PlanStage')),
  );
  expect(distinct(flows.chat.map((entry) => entry.sender))).toEqual(
    distinct(wordsOf('ChatSender')),
  );
  expect(distinct(flows.chat.flatMap((entry) => entry.preview?.kind ?? []))).toEqual(
    distinct(wordsOf('PreviewKind')),
  );
  expect(sections.accounts.map((account) => account.windows[0]!.used)).toEqual([0.72]);
  const lasting = sections.approvals.flatMap((approval) =>
    approval.lasting.length ? [approval.lasting] : [],
  );
  expect(lasting).toHaveLength(1);
  expect(lasting[0]!.map((kind) => [kind.oneFile, kind.changed])).toEqual([
    [false, false],
    [true, true],
  ]);
  expect(new Date(clock).getHours() * 100 + new Date(clock).getMinutes()).toBe(1424);
});

test('sample_calls_answer_about_what_was_asked', async () => {
  const { call } = sampleSource();
  const { sections, flows } = sampleCompany();

  const plans = await Promise.all(
    sections.plans.map((plan) => call('plans.get', { planId: plan.id })),
  );
  expect(plans.map((detail) => detail.plan.id)).toEqual(sections.plans.map((plan) => plan.id));
  expect(
    plans.some(
      (detail) => detail.steps.length === 3 && detail.steps.some((step) => step.deviation),
    ),
  ).toBe(true);

  const project = sections.projects[1]!;
  expect((await call('projects.get', { projectId: project.id })).project).toEqual(project);

  const chatId = flows.chat[0]!.chatId;
  const page = await call('chat.page', { chatId, before: null });
  expect(page.entries).toEqual(flows.chat.filter((entry) => entry.chatId === chatId));

  const said = await call('chat.say', {
    id: 'm1',
    chatId,
    text: 'Bitte mit Semikolon.',
    projectIds: [],
    fileIds: [],
    planFirst: false,
  });
  expect(said.entry).toMatchObject({
    id: 'm1',
    chatId,
    sender: 'ceo',
    text: 'Bitte mit Semikolon.',
  });
});

async function started(source: ReturnType<typeof sampleSource>) {
  const live = new Live();
  const lines: LogLine[] = [];
  const entries: ChatEntry[] = [];
  live.onFlow('log', (items) => lines.push(...items));
  live.onFlow('chat', (items) => entries.push(...items));
  live.start(source);
  await new Promise((resolve) => setTimeout(resolve));
  return { live, lines, entries };
}

test('sample_source_runs_the_live_store', async () => {
  const company = sampleCompany();
  const { live, lines, entries } = await started(sampleSource(company));

  expect(live.status).toBe('live');
  expect(live.section('orders').size).toBe(company.sections.orders.length);
  expect(lines).toEqual(company.flows.log);
  expect(entries).toEqual(company.flows.chat);
});

test('empty_company_has_people_and_nothing_to_do', async () => {
  const { live, lines } = await started(sampleSource(emptyCompany()));

  expect(live.section('people').size).toBe(8);
  expect(live.section('orders').size).toBe(0);
  expect(live.section('accounts').size).toBe(0);
  expect(lines).toEqual([]);
  expect(
    (
      await sampleSource(emptyCompany()).call('log.page', {
        before: null,
        group: null,
        personId: null,
        team: null,
        details: false,
      })
    ).lines,
  ).toEqual([]);
});

test('broken_source_has_no_database', async () => {
  const source = brokenSource();
  const { live } = await started(source);

  expect(live.section('host').get('host')).toMatchObject({ phase: 'noDatabase', since: clock });
  expect(live.section('host').get('host')?.message).not.toBe('');
  expect((await source.call('settings.get', {})).company).toBeNull();
  await source.call('settings.connect', {
    server: 'db.example.org',
    port: 3306,
    name: 'a',
    user: 'a',
    password: null,
    companyId: null,
  });
  await source.call('profile.sync', {});
  await expect(source.call('usage.overview', {})).rejects.toThrow(CallProblem);
});

test('sample_company_agrees_with_itself', () => {
  const { sections, flows } = sampleCompany();

  for (const talk of sections.chats) {
    const lastEntry = flows.chat.filter((entry) => entry.chatId === talk.id).at(-1)!;
    expect([talk.lastText, talk.lastAt]).toEqual([lastEntry.text, lastEntry.at]);
  }
  for (const card of [...sections.approvals, ...sections.questions])
    expect(sections.orders.find((order) => order.id === card.orderId)?.chatId).toBe(card.chatId);
  expect(flows.chat.some((entry) => !entry.read)).toBe(true);
});

test('sample_source_answers_every_follow_with_a_batch', async () => {
  const batches: unknown[] = [];

  sampleSource().follow(
    'sample',
    2,
    (batch) => batches.push(batch),
    () => {},
  );
  await new Promise((resolve) => setTimeout(resolve));

  expect(batches).toEqual([{ epoch: 'sample', seq: 2, fresh: false, changes: [] }]);
});

test('a_build_with_the_sample_company_stops', async () => {
  const root = join(import.meta.dirname, '..');

  await expect(
    resolveConfig({ root, mode: 'sample', logLevel: 'silent' }, 'build'),
  ).rejects.toThrow(/sample company/);
});

test('empty_company_counts_as_loaded', async () => {
  const live = new Live();
  live.start(sampleSource(emptyCompany()));
  await Promise.resolve();

  expect(live.section('questions').size).toBe(0);
  expect(live.isLoaded('questions')).toBe(true);
  live.stop();
});

test('sample_host_waits_until_what_was_stored_is_applied', async () => {
  const source = sampleSource();
  const { live } = await started(source);
  const waits = () => live.section('host').get('host')?.needsApply;
  const view = sampleCompany().calls['settings.get']({});
  const { person } = view;
  expect(waits()).toBe(false);

  await source.call('settings.save', { person, projects: null, company: null, device: null });
  expect(waits()).toBe(true);

  await source.call('settings.apply', {});
  expect(waits()).toBe(false);
});
