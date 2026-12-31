import { CallProblem } from '../api/call';
import type { LiveSource } from '../api/source';
import type {
  AppCalls,
  ConnectAnswer,
  HostView,
  LiveBatch,
  LiveChange,
  SayAnswer,
  SaveAnswer,
  SetMotionRequest,
} from '../api/types.gen';
import { clock, sampleCompany, type Company } from './company';

const epoch = 'sample';

const changes = (of: object): LiveChange[] =>
  Object.entries(of as Record<string, unknown[]>).map(([name, items]) => ({
    name,
    items,
    removed: [],
  }));

// stored, but the running company part was not started with it
const waits = (name: keyof AppCalls, answer: object) =>
  (name === 'settings.save' && (answer as SaveAnswer).problems.length === 0) ||
  (name === 'settings.prepare' && (answer as ConnectAnswer).saved);

export function sampleSource(company: Company = sampleCompany()): LiveSource {
  let host = company.sections.host;
  let stored = 0;
  let tell: (news: object) => void = () => {};

  function change(news: Partial<HostView>) {
    host = host.map((view) => ({ ...view, ...news }));
    tell({ host });
  }

  return {
    label: 'Beispielfirma',
    follow(known, after, onBatch) {
      let stopped = false;
      const timers: ReturnType<typeof setTimeout>[] = [];
      const send = (batch: LiveBatch) => !stopped && onBatch(batch);
      queueMicrotask(() => {
        let seq = known === epoch ? after : 2;
        tell = (news) => send({ epoch, seq: ++seq, fresh: false, changes: changes(news) });
        if (known === epoch) return send({ epoch, seq: after, fresh: false, changes: [] });
        const sections = { ...company.sections, host };
        send({ epoch, seq: 1, fresh: true, changes: changes(sections) });
        const { moments, ...flows } = company.flows;
        send({ epoch, seq: 2, fresh: false, changes: changes(flows) });
        // each moment at its time, so that it is new when it arrives
        for (const moment of moments)
          timers.push(
            setTimeout(
              () => {
                const now = { ...moment, at: new Date().toISOString() };
                send({ epoch, seq: ++seq, fresh: false, changes: changes({ moments: [now] }) });
              },
              Date.parse(moment.at) - Date.parse(clock),
            ),
          );
      });
      return () => {
        stopped = true;
        timers.forEach(clearTimeout);
      };
    },
    async call<N extends keyof AppCalls>(name: N, request: AppCalls[N]['request']) {
      const before = stored;
      const answer = await company.calls[name](request);
      if (waits(name, answer) && host[0]?.phase !== 'needsSetup') {
        stored++;
        change({ needsApply: true });
      }
      if (name === 'settings.apply' && before === stored) change({ needsApply: false });
      if (name === 'settings.motion') change({ motion: (request as SetMotionRequest).on });
      // a real host sends the sentence back to every window
      if (name === 'chat.say') tell({ chat: [(answer as SayAnswer).entry] });
      return answer;
    },
  };
}

const worksWithoutDatabase = ['alarm.', 'settings.', 'profile.'];

// The database is gone: the last state stays, stopping and the settings still work
export function brokenSource(): LiveSource {
  const company = sampleCompany();
  const host = company.sections.host.map((view) => ({
    ...view,
    phase: 'noDatabase' as const,
    message: 'Die Datenbank antwortet nicht.',
    since: clock,
  }));
  const settings = () => ({ ...company.calls['settings.get']({}), company: null });
  const source = sampleSource({
    sections: { ...company.sections, host },
    flows: { chat: [], log: [], moments: [] },
    calls: { ...company.calls, 'settings.get': settings },
  });
  return {
    ...source,
    async call(name, request) {
      if (!worksWithoutDatabase.some((start) => name.startsWith(start)))
        throw new CallProblem('database');
      return source.call(name, request);
    },
  };
}
