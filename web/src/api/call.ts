import { storedSecret } from './secret';
import type { AppCalls, AppError, AppErrorCode } from './types.gen';

export type CallCode = AppErrorCode | 'offline' | 'closed';

const texts: Record<CallCode, string> = {
  refused: 'Das geht so nicht.',
  database: 'Die Datenbank antwortet nicht.',
  offline: 'Floor Zero ist gerade nicht erreichbar.',
  closed: 'Dieses Fenster gehört zum alten Start. Nimm das neue Fenster.',
  missing: 'Das kann Floor Zero noch nicht.',
  failed: 'Das hat nicht geklappt.',
};

const unanswered = 'Floor Zero hat nicht geantwortet. Es ist nicht bekannt, ob es angekommen ist.';
const callWithin = 60_000;

export class CallProblem extends Error {
  readonly code: CallCode;

  // text replaces the fixed one: what the host refused, or what is known about the call
  constructor(code: CallCode, text?: string) {
    super(text || texts[code]);
    this.name = 'CallProblem';
    this.code = code;
  }
}

function post(
  name: string,
  secret: string,
  request: unknown,
  signal?: AbortSignal,
): Promise<Response> {
  return fetch(`/api/${name}`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${secret}`, 'Content-Type': 'application/json' },
    body: JSON.stringify(request),
    signal,
  });
}

async function problemOf(response: Response): Promise<CallProblem> {
  if (response.status === 401) return new CallProblem('closed');
  if (response.status === 503) return new CallProblem('database');
  if (response.status === 501) return new CallProblem('missing');
  const error = (await response.json().catch(() => null)) as AppError | null;
  return error?.code === 'refused'
    ? new CallProblem('refused', error.message)
    : new CallProblem('failed');
}

export async function call<N extends keyof AppCalls>(
  name: N,
  request: AppCalls[N]['request'],
): Promise<AppCalls[N]['answer']> {
  const secret = storedSecret();
  if (secret === null) throw new CallProblem('closed');
  const limit = AbortSignal.timeout(callWithin);
  const fail = (code: CallCode) => () => {
    throw limit.aborted ? new CallProblem('offline', unanswered) : new CallProblem(code);
  };
  const response = await post(name, secret, request, limit).catch(fail('offline'));
  if (!response.ok) throw await problemOf(response);
  return (await response.json().catch(fail('failed'))) as AppCalls[N]['answer'];
}

const answerWithin = 5000;

// A socket gives no status, so an unknown call asks the host before every connect
export async function askHost(): Promise<'accepted' | 'refused' | 'unreachable'> {
  const secret = storedSecret();
  if (secret === null) return 'refused';
  const response = await post('alive', secret, {}, AbortSignal.timeout(answerWithin)).catch(
    () => null,
  );
  if (response?.status === 401) return 'refused';
  // a proxy without a host behind it answers with a server error
  return response && (response.status < 500 || response.status === 501)
    ? 'accepted'
    : 'unreachable';
}
