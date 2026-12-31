import { afterEach, beforeEach, expect, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import App from '../../src/App.svelte';
import { live } from '../../src/api/live.svelte';
import type { LiveSource } from '../../src/api/source';
import type { OrderView, QuestionView } from '../../src/api/types.gen';
import { layout } from '../../src/frame/layout.svelte';
import { copies } from '../../src/motion/flights.svelte.js';
import { setMotion } from '../../src/motion/timing';
import { sampleCompany } from '../../src/sample/company';
import type { MountStage, Stage } from '../../src/stage/stage';
import { forgetLastClick } from './clicks';
import { calm, frames } from './frames';
import { pushingSample } from './pushing';
import { ScriptedSource } from './scriptedSource';

export const company = sampleCompany();
const people = company.sections.people;
export const personOf = (role: string) => people.find((person) => person.role === role)!;
// the chat opens with the newest talk
export const newest = [...company.sections.chats].sort((one, other) =>
  other.lastAt.localeCompare(one.lastAt),
)[0]!.id;
export const timo = personOf('devops');
export const kai = personOf('allrounder');

const seat = (id: string) => people.findIndex((person) => person.id === id);
export const personAt = (id: string) => new DOMRect(120 + seat(id) * 70, 300, 30, 60);
export const deskAt = (id: string) => new DOMRect(110 + seat(id) * 70, 470, 56, 32);

const seated: Stage['where'] = ({ kind, id }) =>
  seat(id) < 0 ? null : kind === 'desk' ? deskAt(id) : personAt(id);

const mountWith =
  (where: Stage['where']): MountStage =>
  () => ({
    update: () => {},
    cover: () => {},
    look: () => {},
    where,
    pause: () => {},
    destroy: () => {},
  });

export function everyJourneyStartsAfresh(): void {
  beforeEach(async () => {
    await page.viewport(1440, 900);
    forgetLastClick();
  });

  afterEach(() => {
    layout.close();
    layout.close();
    copies.clear();
    const source = new ScriptedSource();
    live.start(source);
    source.last.batch({ epoch: 'none', seq: 1, fresh: true, changes: [] });
    live.stop();
    vi.restoreAllMocks();
    setMotion(true);
    sessionStorage.clear();
  });
}

// nothing else waits in the to-dos, so the row of a finished order is in sight
export const fewTodos = { orders: [], questions: [], approvals: [], plans: [] };

interface Opening {
  motion?: boolean;
  over?: Partial<typeof company.sections>;
  where?: Stage['where'];
  // stands in for the host where it shall be slow or refuse
  host?: (call: LiveSource['call']) => LiveSource['call'];
}

export async function open({ motion = true, over, where = seated, host }: Opening = {}) {
  // its own host, which remembers only what this test wrote
  const fresh = sampleCompany();
  const view = fresh.sections.host.map((one) => ({ ...one, motion }));
  const sections = { ...fresh.sections, host: view, ...over };
  const sample = pushingSample({ ...fresh, sections });
  if (host) sample.source.call = host(sample.source.call);
  live.start(sample.source);
  await render(App, { mount: mountWith(where) });
  await calm();
  await pause(100);
  return sample.push;
}

export const order = (over: Partial<OrderView> = {}): OrderView => ({
  ...company.sections.orders[0]!,
  id: crypto.randomUUID(),
  number: 40,
  title: 'Grenzfälle prüfen',
  personId: kai.id,
  state: 'running',
  ...over,
});

export const question = (over: Partial<QuestionView> = {}): QuestionView => ({
  ...company.sections.questions[0]!,
  id: crypto.randomUUID(),
  number: 40,
  text: 'Soll die Kopfzeile bleiben?',
  personId: timo.id,
  state: 'open',
  ...over,
});

export const change = (name: string, ...items: object[]) => ({ name, items, removed: [] });

export const copy = () => document.querySelector<HTMLElement>('.copy');
export const stream = () => document.querySelector('body > canvas[aria-hidden]');
export const nav = (name: RegExp) => page.getByRole('navigation').getByRole('button', { name });
export const rectOf = (element: Element) => element.getBoundingClientRect();
export const middle = ({ x, y, width, height }: DOMRect) => ({
  x: x + width / 2,
  y: y + height / 2,
});
export const apart = (one: DOMRect, other: DOMRect) =>
  Math.hypot(middle(one).x - middle(other).x, middle(one).y - middle(other).y);

export async function started(): Promise<HTMLElement> {
  await expect.poll(copy, { interval: 5 }).not.toBeNull();
  return copy()!;
}

// every place of the copy until it has landed
export async function landing(seen: DOMRect[] = []): Promise<DOMRect[]> {
  const until = performance.now() + 8000;
  while (copy() && performance.now() < until) {
    seen.push(rectOf(copy()!));
    await frames(1);
  }
  expect(copy()).toBeNull();
  return seen;
}

// this browser draws far more than 60 frames a second, so waits go by the clock
export const pause = (milliseconds: number) =>
  new Promise((done) => setTimeout(done, milliseconds));

export async function quiet(milliseconds = 800): Promise<void> {
  const until = performance.now() + milliseconds;
  while (performance.now() < until) {
    await frames(1);
    expect(copy()).toBeNull();
  }
}
