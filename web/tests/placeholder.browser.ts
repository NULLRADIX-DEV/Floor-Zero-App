import { afterEach, expect, test, vi } from 'vitest';
import { page } from 'vitest/browser';
import '../src/look/base.css';
import type { ActivityKind } from '../src/api/types.gen';
import { mountPlaceholder } from '../src/stage/placeholder/mount';
import type { Stage, StagePerson, StageTarget } from '../src/stage/stage';
import { calm, frames } from './support/frames';

const team: readonly (readonly [string, string, ActivityKind])[] = [
  ['cto', 'Helena Voss', 'talking'],
  ['dev-manager', 'Ruben Thaler', 'planning'],
  ['allrounder', 'Kai Nowak', 'writing'],
  ['backend', 'Jonas Weidt', 'running'],
  ['frontend', 'Nadja Roth', 'searching'],
  ['devops', 'Timo Krug', 'waiting'],
  ['tester', 'Paul Ebner', 'reviewing'],
  ['logic-reviewer', 'Mira Stein', 'free'],
];

const people = (change: Partial<StagePerson> = {}): StagePerson[] =>
  team.map(([role, name, activity]) => ({
    id: `id-${role}`,
    name,
    role,
    activity,
    doing: 'Lässt die Tests laufen',
    ...(change.id === `id-${role}` ? change : {}),
  }));

const person = (role: string): StageTarget => ({ kind: 'person', id: `id-${role}` });
const picked = vi.fn();
let stage: Stage | undefined;
let host: HTMLElement;

async function open(): Promise<Stage> {
  host = document.createElement('div');
  host.style.cssText = 'position: fixed; inset: 0';
  document.body.append(host);
  stage = mountPlaceholder(host, picked);
  stage.update(people());
  await calm();
  return stage;
}

const names = () => [...host.querySelectorAll('button')];

function overlaps(one: DOMRect, other: DOMRect): boolean {
  return (
    one.left < other.right &&
    other.left < one.right &&
    one.top < other.bottom &&
    other.top < one.bottom
  );
}

function expectReadableNames(): void {
  const boxes = names().map((button) => button.getBoundingClientRect());
  for (const [index, box] of boxes.entries()) {
    expect(box.left).toBeGreaterThanOrEqual(0);
    expect(box.right).toBeLessThanOrEqual(innerWidth);
    for (const other of boxes.slice(index + 1)) expect(overlaps(box, other)).toBe(false);
  }
}

function brightest(rect: DOMRect): number {
  const canvas = host.querySelector('canvas')!;
  const from = canvas.getBoundingClientRect();
  const scale = canvas.width / from.width;
  const { data } = canvas
    .getContext('2d')!
    .getImageData(
      (rect.x - from.x) * scale,
      (rect.y - from.y) * scale,
      rect.width * scale,
      rect.height * scale,
    );
  return Math.max(...data.filter((_, index) => index % 4 === 0));
}

afterEach(async () => {
  stage?.destroy();
  host.remove();
  picked.mockClear();
  vi.restoreAllMocks();
  await page.viewport(1440, 900);
});

test('name_on_the_plan_opens_the_talk', async () => {
  await open();

  await page.getByRole('button', { name: /Helena Voss/ }).click();

  expect(picked).toHaveBeenCalledExactlyOnceWith(person('cto'));
  expect(names()).toHaveLength(8);
  expect(names()[0]!.textContent).toContain('Lässt die Tests laufen');
});

test('person_has_a_place_on_the_screen', async () => {
  const stage = await open();
  const rects = team.map(([role]) => stage.where(person(role))!);

  for (const [index, rect] of rects.entries()) {
    expect(rect.width).toBeGreaterThan(0);
    for (const other of rects.slice(index + 1)) expect(overlaps(rect, other)).toBe(false);
  }
  expect(stage.where({ kind: 'desk', id: 'cto' })).toEqual(rects[0]);
  expect(stage.where(person('nobody'))).toBeNull();
  expect(brightest(rects[2]!)).toBeGreaterThan(brightest(rects[7]!));
  expectReadableNames();

  const cover = { top: 64, right: 372, bottom: 80, left: 340 };
  stage.cover(cover);
  for (const [role] of team) {
    const rect = stage.where(person(role))!;
    expect(rect.left).toBeGreaterThanOrEqual(cover.left);
    expect(rect.right).toBeLessThanOrEqual(1440 - cover.right);
    expect(rect.top).toBeGreaterThanOrEqual(cover.top);
    expect(rect.bottom).toBeLessThanOrEqual(900 - cover.bottom);
  }

  stage.cover({ ...cover, left: 1440 });
  expect(stage.where(person('cto'))).toBeNull();
  expect(names().every((button) => button.checkVisibility())).toBe(false);

  await page.viewport(390, 844);
  stage.cover({ top: 64, right: 0, bottom: 80, left: 0 });
  await calm();
  expect(stage.where(person('cto'))).not.toBeNull();
  expectReadableNames();
});

test('placeholder_draws_only_on_change', async () => {
  const draws = vi.spyOn(CanvasRenderingContext2D.prototype, 'clearRect');
  const stage = await open();
  const drawn = async (change: () => void) => {
    const before = draws.mock.calls.length;
    change();
    await frames(3);
    return draws.mock.calls.length > before;
  };

  expect(draws).toHaveBeenCalled();
  expect(await drawn(() => {})).toBe(false);
  expect(await drawn(() => stage.update(people()))).toBe(false);
  expect(await drawn(() => stage.cover({ top: 0, right: 0, bottom: 0, left: 0 }))).toBe(false);
  expect(await drawn(() => stage.update(people({ id: 'id-cto', activity: 'free' })))).toBe(true);
  expect(await drawn(() => stage.look(person('cto')))).toBe(true);
  expect(await drawn(() => stage.look(person('cto')))).toBe(false);
  expect(await drawn(() => (host.style.right = '200px'))).toBe(true);
  expect(await drawn(() => stage.pause(true))).toBe(false);
  expect(await drawn(() => stage.update(people()))).toBe(false);
  expect(await drawn(() => stage.pause(false))).toBe(true);

  stage.destroy();
  expect(host.childElementCount).toBe(0);
});
