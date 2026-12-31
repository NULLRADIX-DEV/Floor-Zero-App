import { live } from './live.svelte';
import { forgetTicket, keepSecret, keepTicket, storedSecret, storedTicket } from './secret';

const pauses = [1000, 2000, 4000, 8000, 15_000];
const answerWithin = 5000;

// asks until the host says something, a lost answer is neither yes nor no
async function ask(ticket: string): Promise<Response> {
  for (let tried = 0; ; tried++) {
    const response = await fetch('/enter', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ticket }),
      signal: AbortSignal.timeout(answerWithin),
    }).catch(() => null);
    // a proxy without a host behind it answers with a server error
    if (response && response.status < 500) return response;
    const pause = pauses[Math.min(tried, pauses.length - 1)];
    await new Promise((resolve) => setTimeout(resolve, pause));
  }
}

async function secretOf(response: Response): Promise<string | null> {
  if (!response.ok) return null;
  const answer = (await response.json().catch(() => null)) as { secret?: unknown } | null;
  return typeof answer?.secret === 'string' ? answer.secret : null;
}

// false: this window has no way in
export async function enter(): Promise<boolean> {
  const linked = location.hash.slice(1);
  if (linked) {
    keepTicket(linked);
    history.replaceState(history.state, '', location.pathname + location.search);
  }
  // kept until the host answered, so a reload does not lose it
  const ticket = storedTicket();
  if (ticket === null) return storedSecret() !== null;
  live.waiting();
  const secret = await secretOf(await ask(ticket));
  // a used link must not cost the good secret, an old one is refused by the next call
  if (secret !== null) keepSecret(secret);
  forgetTicket();
  return storedSecret() !== null;
}
