import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import { live } from '../../src/api/live.svelte';
import type { ChatEntry } from '../../src/api/types.gen';
import '../../src/look/base.css';
import { setMotion } from '../../src/motion/timing';
import { sampleCompany } from '../../src/sample/company';
import { sampleSource } from '../../src/sample/sampleSource';
import ApprovalCard from '../../src/views/chat/cards/ApprovalCard.svelte';
import PlanCard from '../../src/views/chat/cards/PlanCard.svelte';
import PreviewCard from '../../src/views/chat/cards/PreviewCard.svelte';
import QuestionCard from '../../src/views/chat/cards/QuestionCard.svelte';
import { calm } from '../support/frames';

const entries = sampleCompany().flows.chat;
const find = (has: (entry: ChatEntry) => boolean) => entries.find(has)!;

const cards = [
  ['question', QuestionCard, find((entry) => entry.question?.state === 'open')],
  ['question-answered', QuestionCard, find((entry) => entry.question?.state === 'answered')],
  ['approval-lasting', ApprovalCard, find((entry) => (entry.approval?.lasting.length ?? 0) > 0)],
  ['approval-granted', ApprovalCard, find((entry) => entry.approval?.state === 'granted')],
  ['plan', PlanCard, find((entry) => entry.plan?.stage === 'waitsForYou')],
  ['preview-file', PreviewCard, find((entry) => entry.preview?.kind === 'text')],
  ['preview-elsewhere', PreviewCard, find((entry) => entry.preview?.here === false)],
] as const;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date(2026, 0, 15, 14, 24) });
  setMotion(false);
  live.start(sampleSource());
});

afterEach(() => {
  live.stop();
  vi.useRealTimers();
});

for (const width of [1440, 390]) {
  test.for(cards)(`card_looks_the_same ${width} %s`, async ([name, card, entry]) => {
    await page.viewport(width, 900);
    const holder = document.body.appendChild(document.createElement('div'));
    holder.style.width = `${Math.min(width, 372)}px`;
    holder.style.padding = 'var(--space-24)';
    await render(card, { target: holder, props: { entry } });
    await calm();

    await expect.element(page.elementLocator(holder)).toMatchScreenshot(`${name}-${width}`);
    holder.remove();
  });
}
