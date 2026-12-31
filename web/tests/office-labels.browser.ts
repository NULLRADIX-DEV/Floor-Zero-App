import axe from 'axe-core';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page } from 'vitest/browser';
import '../src/look/base.css';
import { pace } from '../src/motion/pace';
import { setMotion, timing } from '../src/motion/timing';
import Labels from '../src/office/labels/Labels.svelte';
import { Labels as Names, type LabelView } from '../src/office/labels/labels.svelte.js';
import { OfficeCamera } from '../src/office/camera/camera';
import { seats } from '../src/office/floor/seats';
import type { Project } from '../src/office/labels/anchors';
import type { Company, Figure } from '../src/office/sim/shapes';
import type { OfficePerson, OfficeState } from '../src/office/state';
import { calm, frames } from './support/frames';
import { person } from './support/officePeople';

const project: Project = ({ x, y, z }) => ({ x: 40 + x * 40, y: 80 + z * 26 - y * 30, depth: 0 });

const everywhere = { top: 0, right: 0, bottom: 0, left: 0 };
const covered = { ...everywhere, bottom: 900 };

const view: LabelView = {
  id: 'solid',
  place: { level: 'overview' },
  width: 1440,
  height: 900,
  edges: everywhere,
  hovered: null,
  seconds: 1 / 60,
  motion: true,
};

const figure = (id: string, x: number, z: number, speech = ''): Figure =>
  ({ id, x, z, y: 0, yaw: 0, seated: 1, speech }) as Figure;

function company(figures: readonly Figure[]): Company {
  return {
    figures,
    chairs: [],
    active: new Set(),
    figure: (id) => figures.find((one) => one.id === id) ?? null,
    counts: () => ({ working: 0, waiting: 0, archive: 0, pause: 0 }),
  };
}

const kai = person('kai', {
  name: 'Kai Nowak',
  role: 'allrounder',
  title: 'Allrounder',
  doing: 'Ändert summe.cs',
});

// fades run on the clock of the test, a busy machine cannot skip them
function fade(milliseconds = 1000 / 60): void {
  for (const animation of document.getAnimations()) {
    animation.pause();
    animation.currentTime = Number(animation.currentTime) + milliseconds;
  }
}

async function show(people: OfficePerson[], figures: Figure[], on: Partial<LabelView> = {}) {
  const picked: string[] = [];
  const labels = new Names({
    person: (id) => picked.push(id),
    room: (id) => picked.push(id),
  });
  labels.update({ people } as unknown as OfficeState);
  const screen = await render(Labels, { labels, dots: on.id === 'dots' });
  const world = {
    view: { ...view, ...on },
    project,
    company: company(figures),
    labels,
    picked,
    screen,
    container: screen.container,
    async frame() {
      await frames(1);
      labels.step(world.company, world.project, world.view);
      fade();
    },
    async step(count = 3) {
      for (let round = 0; round < count; round += 1) await world.frame();
    },
  };
  await world.step();
  return world;
}

type World = Awaited<ReturnType<typeof show>>;

const tagOf = (world: World, name: string) =>
  [...world.container.querySelectorAll<HTMLElement>('button')].find(
    (one) => (one.querySelector('.name') ?? one).textContent!.trim() === name,
  )!;

// what the last frame painted: middle and lower edge
function painted(element: HTMLElement) {
  const { x, width, bottom } = element.getBoundingClientRect();
  return { x: x + width / 2, y: bottom, o: Number(getComputedStyle(element).opacity) };
}

type Painted = ReturnType<typeof painted>;

async function record(
  world: World,
  element: HTMLElement,
  count: number,
  each: (index: number) => void = () => {},
): Promise<Painted[]> {
  const seen: Painted[] = [];
  for (let index = 0; index < count; index += 1) {
    await frames(1);
    seen.push(painted(element));
    each(index);
    world.labels.step(world.company, world.project, world.view);
    fade();
  }
  return seen;
}

const stepsOf = (seen: Painted[]) =>
  seen.slice(1).map((now, index) => Math.hypot(now.x - seen[index]!.x, now.y - seen[index]!.y));

// the floor of the pause room, no desk anywhere near
const free = () => figure('kai', 20, 29);
const headOf = (one: Figure) => project({ x: one.x, y: 1.5, z: one.z });
const move = (one: Figure, x: number) => Object.assign(one, { x });

const named = (name: RegExp | string) => page.getByRole('button', { name });
const opacity = (element: Element) => getComputedStyle(element).opacity;

beforeEach(async () => {
  await page.viewport(1440, 900);
  setMotion(false);
  await calm();
});

afterEach(() => {
  setMotion(true);
  vi.restoreAllMocks();
});

test('name_tells_person_and_work', async () => {
  const asking = { ...kai, hand: true };
  const shown = await show([asking], [figure('kai', 5, 12)]);
  const button = named('Kai Nowak, Allrounder: Ändert summe.cs, wartet auf dich');

  await expect.element(button).toBeInTheDocument();
  const seen = button.element().textContent!;
  expect(seen.indexOf('wartet auf dich')).toBeGreaterThan(seen.indexOf('Ändert summe.cs'));
  await button.click();
  expect(shown.picked).toEqual(['kai']);
});

test('hidden_name_appears_with_focus', async () => {
  const shown = await show(
    [kai, person('other', { role: 'cto' })],
    [figure('kai', 5, 12), figure('other', 5, 12)],
    { place: { level: 'room', room: 'media' } },
  );
  const button = named(/Kai Nowak/).element() as HTMLElement;
  expect(opacity(button)).toBe('0');

  button.focus();
  await shown.step();

  expect(opacity(button)).toBe('1');
});

test('arrows_go_through_the_people_of_a_room', async () => {
  const mira = person('mira', { role: 'backend' });
  const ruben = person('ruben', { role: 'cto' });
  await show([kai, mira, ruben], []);
  const button = (name: RegExp) => named(name).element() as HTMLElement;
  const press = (key: string) =>
    document.activeElement!.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));

  button(/Kai/).focus();
  press('ArrowRight');
  expect(document.activeElement).toBe(button(/mira/));
  press('ArrowRight');
  expect(document.activeElement).toBe(button(/Kai/));
});

test('rooms_come_before_people_in_tab_order', async () => {
  const shown = await show([kai, person('ruben', { role: 'cto' })], []);
  const buttons = [...shown.container.querySelectorAll('button')];
  const texts = buttons.map((one) => one.textContent!.trim());
  const lastRoom = buttons.findLastIndex((one) => one.classList.contains('room'));
  const startOf = (name: string) => texts.findIndex((text) => text.startsWith(name));

  expect(lastRoom).toBeLessThan(buttons.findIndex((one) => one.classList.contains('who')));
  expect(startOf('ruben')).toBeLessThan(startOf('Kai'));
});

test('strange_text_stays_text', async () => {
  const strange = '<img src=x onerror=alert(1)>';
  const shown = await show(
    [{ ...kai, name: strange, doing: strange }],
    [figure('kai', 5, 12, strange)],
  );

  expect(shown.container.querySelector('img')).toBeNull();
  expect(shown.container.textContent).toContain(strange);
});

test('long_word_does_not_break_the_label', async () => {
  const shown = await show(
    [{ ...kai, doing: 'a'.repeat(300) }],
    [figure('kai', 5, 12, 'b'.repeat(300))],
    { place: { level: 'person', person: 'kai' } },
  );
  const button = named(/Kai Nowak/).element();
  const speech = shown.container.querySelector('.speech')!;

  expect(speech.textContent).toHaveLength(121);
  expect(speech.getBoundingClientRect().width).toBeLessThanOrEqual(230);
  expect(button.getBoundingClientRect().width).toBeLessThanOrEqual(250);
  expect(button.scrollWidth).toBeLessThanOrEqual(button.clientWidth);
});

test('labels_have_no_barriers', async () => {
  const shown = await show(
    [{ ...kai, hand: true }],
    [figure('kai', 5, 12, 'Ich frage kurz nach.')],
    {
      place: { level: 'person', person: 'kai' },
    },
  );

  // the spoken name also says the title, so it cannot repeat the visible text word for word
  const rule = 'label-content-name-mismatch';
  const layer = shown.container.firstElementChild!;
  const rest = await axe.run(layer, { rules: { [rule]: { enabled: false } } });
  const rooms = await axe.run(
    { include: layer, exclude: '.who' },
    { runOnly: { type: 'rule', values: [rule] } },
  );

  expect([...rest.violations, ...rooms.violations]).toEqual([]);
});

test('thirty_labels_do_not_read_the_layout_per_frame', async () => {
  const people = Array.from({ length: 30 }, (_, index) => person(`p${index}`));
  const figures = people.map((one, index) =>
    figure(one.id, 2 + (index % 10) * 3, 4 + Math.floor(index / 10) * 9),
  );
  const shown = await show(people, figures);
  timing();
  const reads = [
    vi.spyOn(Element.prototype, 'getBoundingClientRect'),
    vi.spyOn(Element.prototype, 'clientWidth', 'get'),
    vi.spyOn(HTMLElement.prototype, 'offsetWidth', 'get'),
    vi.spyOn(HTMLElement.prototype, 'offsetHeight', 'get'),
    vi.spyOn(window, 'getComputedStyle'),
  ];

  for (let frame = 0; frame < 60; frame += 1) {
    await frames(1);
    const moved: Project = (point) => ({ ...project(point), x: project(point).x + frame });
    shown.labels.step(shown.company, moved, view);
  }

  for (const read of reads) expect(read).not.toHaveBeenCalled();
});

test('the_person_is_called_du_and_the_room_ceo', async () => {
  await show([kai], []);

  await expect.element(page.getByRole('button', { name: 'Du', exact: true })).toBeInTheDocument();
  expect(page.getByRole('button', { name: 'CEO', exact: true }).elements()).toHaveLength(1);
});

const above = (name: HTMLElement, one: Figure) => {
  const head = headOf(one);
  const { x, y } = painted(name);
  return { aside: x - head.x, over: head.y - y };
};

test('a_name_stays_close_above_its_head_and_follows_it_exactly', async () => {
  setMotion(true);
  const one = free();
  const world = await show([kai], [one]);
  const name = tagOf(world, 'Kai Nowak');

  const seen = await record(world, name, 20, () => move(one, one.x + 0.1));
  await frames(1);

  expect(Math.abs(above(name, one).aside)).toBeLessThanOrEqual(1);
  expect(above(name, one).over).toBeGreaterThanOrEqual(0);
  expect(above(name, one).over).toBeLessThanOrEqual(10);
  for (const step of stepsOf(seen).slice(1)) expect(Math.abs(step - 4)).toBeLessThanOrEqual(1);
});

// a colleague with the higher rank walks up, Kai has to make room
async function crowded(motion: boolean) {
  setMotion(motion);
  const one = free();
  const other = figure('boss', 26, 29);
  const world = await show([kai, person('boss', { role: 'cto' })], [one, other]);
  const name = tagOf(world, 'Kai Nowak');
  const seen = await record(world, name, 220, (index) => {
    if (index > 5) move(other, Math.max(one.x + 0.5, other.x - 0.05));
  });
  return { world, one, other, name, seen, way: seen[0]!.y - seen.at(-1)!.y };
}

test('a_name_moves_up_smoothly_to_make_room', async () => {
  const { world, one, name, seen, way } = await crowded(true);

  expect(way).toBeGreaterThan(15);
  expect(way).toBeLessThanOrEqual(53);
  expect(Math.abs(above(name, one).aside)).toBeLessThanOrEqual(1);
  for (const step of stepsOf(seen)) expect(step).toBeLessThan(way / 3);
  expect(stepsOf(seen).filter((step) => step > 0).length).toBeGreaterThan(8);
  expect(stepsOf(seen).slice(-10)).toEqual(Array(10).fill(0));
  expect(world.labels.stale).toBe(false);
});

test('without_motion_the_lift_is_at_once', async () => {
  const { seen, way } = await crowded(false);

  expect(Math.max(...stepsOf(seen))).toBeCloseTo(way, 0);
});

test('a_change_of_size_never_moves_the_anchor', async () => {
  const one = free();
  const world = await show([kai], [one]);
  const name = tagOf(world, 'Kai Nowak');

  const seen = await record(world, name, 30, (index) => {
    if (index === 5) Object.assign(one, { speech: 'Drei Fragen sind noch offen.' });
    if (index === 12) world.view.hovered = 'kai';
    if (index === 19) Object.assign(one, { speech: '' });
    if (index === 24) world.view.hovered = null;
  });

  for (const now of seen) {
    expect(Math.abs(now.x - seen[0]!.x)).toBeLessThanOrEqual(1);
    expect(Math.abs(now.y - seen[0]!.y)).toBeLessThanOrEqual(1);
  }
});

test('a_fading_name_goes_with_its_person', async () => {
  setMotion(true);
  const one = free();
  const world = await show([kai], [one]);
  const name = tagOf(world, 'Kai Nowak');
  await world.step(30);
  world.view.place = { level: 'room', room: 'media' };

  const seen = await record(world, name, 8, () => move(one, one.x + 0.5));

  const fading = seen.slice(3).filter((now) => now.o > 0);
  expect(fading.length).toBeGreaterThan(1);
  for (const step of stepsOf(fading)) expect(Math.abs(step - 20)).toBeLessThanOrEqual(1);
});

test('a_name_that_lost_its_room_rests_before_it_returns', async () => {
  setMotion(true);
  const world = await show([kai], [free()]);
  const name = tagOf(world, 'Kai Nowak');
  const shown = () => name.classList.contains('shown');
  await world.step(40);
  world.view.edges = covered;
  await world.step(2);
  expect(shown()).toBe(false);

  world.view.edges = everywhere;
  await world.step(Math.floor(pace.labelRest * 3 * 60) - 6);
  expect(shown()).toBe(false);
  expect(world.labels.stale).toBe(true);
  await world.step(10);
  expect(shown()).toBe(true);
});

test('an_office_without_motion_holds_no_name_back', async () => {
  // the look still moves, only the office was told to stand still
  setMotion(true);
  const world = await show([kai], [free()], { motion: false });
  const name = tagOf(world, 'Kai Nowak');
  world.view.edges = covered;
  await world.step(2);
  world.view.edges = everywhere;
  await world.step(1);

  expect(name.classList.contains('shown')).toBe(true);
  await world.step(2);
  expect(world.labels.stale).toBe(false);
});

test('a_raised_hand_does_not_rest', async () => {
  setMotion(true);
  const world = await show([{ ...kai, hand: true }], [free()]);
  const name = tagOf(world, 'Kai Nowak');
  world.view.edges = covered;
  await world.step(2);
  world.view.edges = everywhere;
  await world.step(1);

  expect(name.classList.contains('shown')).toBe(true);
});

test('a_bubble_comes_and_goes_without_moving_its_name', async () => {
  const one = free();
  // a head just above, where the bubble would be
  const above = figure('other', 20, 27.7);
  const world = await show([kai], [one, above]);
  const name = tagOf(world, 'Kai Nowak');
  const at = painted(name);

  Object.assign(one, { speech: 'Moin!' });
  await world.step();
  expect(painted(name)).toEqual(at);
  Object.assign(one, { speech: '' });
  await world.step();

  expect(painted(name)).toEqual(at);
});

test('in_a_room_the_work_shows_where_there_is_room', async () => {
  for (const id of ['solid', 'dots'] as const) {
    const place = { level: 'room', room: 'pause' } as const;
    const people = [kai, person('boss', { role: 'cto', doing: 'Liest' })];
    const figures = [free(), figure('boss', 29, 29)];
    const world = await show(people, figures, { id, place });
    const told = (name: string) => visible(tagOf(world, name), '.doing');
    expect([told('Kai Nowak'), told('boss')]).toEqual([true, true]);

    // the other one steps right behind: the box with the work would cover that name
    Object.assign(figures[1]!, { x: 20, z: 27.6 });
    await world.step(200);
    const [first, second] = ['Kai Nowak', 'boss'].map((name) => tagOf(world, name));
    expect(told('Kai Nowak')).toBe(false);
    expect([first!, second!].every((tag) => tag.classList.contains('shown'))).toBe(true);
    const [a, b] = [first!, second!].map((tag) => tag.getBoundingClientRect());
    expect(a!.top >= b!.bottom || b!.top >= a!.bottom).toBe(true);
    await world.screen.unmount();
  }
});

test('names_are_larger_close_up', async () => {
  const world = await show([kai], [free()]);
  const name = tagOf(world, 'Kai Nowak');
  const size = () => parseFloat(getComputedStyle(name.querySelector('.name')!).fontSize);
  const far = size();

  world.project = (point) => ({ ...project(point), y: 800 - point.y * 90 });
  await world.step();

  expect(size()).toBeGreaterThan(far);
});

const sitters = seats
  .filter((seat) => !/^(planning|sofa)-|^ceo$/.test(seat.id))
  .slice(0, 30)
  .map(({ id, x, z }) => ({ id, x, z, y: 0, yaw: 0, seated: 1, speech: '' }) as Figure);

// steps of 1/30 s, half the pictures of a turn in real frames
const turned = { steps: 300, seconds: 1 / 30, rest: 15, moving: 6 };

// pairs of names and titles that can both be read and lie over each other
function readTogether(container: HTMLElement): number {
  const boxes = [...container.querySelectorAll<HTMLElement>('button')].flatMap((button) => {
    if (Number(getComputedStyle(button).opacity) < 0.25) return [];
    const parts = button.querySelectorAll('.card, .speech');
    return [...(parts.length ? parts : [button])].map((part) => ({
      button,
      rect: part.getBoundingClientRect(),
    }));
  });
  return boxes.reduce((pairs, one, index) => {
    const covering = boxes.slice(index + 1).filter(({ button, rect }) => {
      const width = Math.min(one.rect.right, rect.right) - Math.max(one.rect.left, rect.left);
      const height = Math.min(one.rect.bottom, rect.bottom) - Math.max(one.rect.top, rect.top);
      return button !== one.button && width > 0.5 && height > 0.5;
    });
    return pairs + covering.length;
  }, 0);
}

test.for(['solid', 'dots'] as const)(
  'a_full_turn_is_calm_and_every_name_stays_at_its_head %s',
  { timeout: 120000 },
  async (id) => {
    setMotion(true);
    const people = sitters.map((one) => person(one.id, { name: `Person ${one.id}`, role: one.id }));
    const camera = new OfficeCamera();
    camera.free({ width: 1440, height: 900 });
    camera.view(id, 1);
    const sim = company(sitters);
    camera.step(1 / 60, sim);
    const world = await show(people, sitters, { id });
    world.project = (point) => camera.project(point);
    await world.step(30);
    world.view.seconds = turned.seconds;

    const names = sitters.map((one) => ({ one, name: tagOf(world, `Person ${one.id}`) }));
    const was = names.map(() => ({ shown: '', changed: -99, lift: 0, moved: -99, way: 0 }));
    let reversals = 0;
    let worstAside = 0;
    let furthest = 0;
    let together = 0;
    let changes = 0;
    for (let frame = 0; frame < turned.steps; frame += 1) {
      await frames(1);
      for (const [index, { one, name }] of names.entries()) {
        const state = was[index]!;
        const shown = String(name.classList.contains('shown'));
        if (state.shown && shown !== state.shown) {
          changes += 1;
          if (frame - state.changed < turned.rest) reversals += 1;
          state.changed = frame;
        }
        state.shown = shown;
        const head = camera.project({ x: one.x, y: 1.5, z: one.z });
        const box = name.getBoundingClientRect();
        const lift = head.y - box.bottom;
        const way = Math.abs(lift - state.lift) > turned.moving ? Math.sign(lift - state.lift) : 0;
        if (shown === 'true' && way) {
          if (way !== state.way && frame - state.moved < turned.rest) reversals += 1;
          state.way = way;
          state.moved = frame;
        }
        state.lift = lift;
        if (shown !== 'true') continue;
        worstAside = Math.max(worstAside, Math.abs(box.x + box.width / 2 - head.x));
        furthest = Math.max(furthest, lift);
      }
      together += readTogether(world.container);
      camera.turn((2 * Math.PI) / turned.steps, 0);
      camera.step(turned.seconds, sim);
      world.labels.step(sim, world.project, world.view);
      fade(turned.seconds * 1000);
    }

    const perMinute = changes / ((turned.steps * turned.seconds) / 60) / sitters.length;
    console.info(id, { reversals, worstAside, furthest, together, perMinute });
    expect(together).toBe(0);
    expect(perMinute).toBeLessThan(6);
    expect(reversals).toBe(0);
    // whole pixels
    expect(worstAside).toBeLessThanOrEqual(1);
    expect(furthest).toBeLessThanOrEqual(60);
  },
);

const visible = (name: HTMLElement, part: string) => {
  const style = getComputedStyle(name.querySelector(part)!);
  return style.display !== 'none' && style.visibility !== 'hidden';
};

const shownAs = (name: HTMLElement, part: string) =>
  getComputedStyle(name.querySelector(part)!).display;

test('the_work_shows_on_hover_and_for_the_chosen_one', async () => {
  const world = await show([kai], [free()]);
  const work = () => visible(tagOf(world, 'Kai Nowak'), '.doing');
  expect(work()).toBe(false);

  world.view.hovered = 'kai';
  await world.step();
  expect(work()).toBe(true);

  world.view.hovered = null;
  await world.step();
  expect(work()).toBe(false);

  world.view.place = { level: 'person', person: 'kai' };
  await world.step();
  expect(work()).toBe(true);
});

test('in_the_solid_room_view_a_name_stands_in_a_narrow_box', async () => {
  const world = await show([kai], [free()], { place: { level: 'room', room: 'pause' } });
  const card = getComputedStyle(tagOf(world, 'Kai Nowak').querySelector('.card')!);

  expect([card.paddingTop, card.paddingLeft, card.borderTopWidth]).toEqual(['2px', '8px', '1px']);
});

test('the_dotted_room_view_shows_the_work', async () => {
  const world = await show([kai], [free()], {
    id: 'dots',
    place: { level: 'room', room: 'pause' },
  });

  expect(visible(tagOf(world, 'Kai Nowak'), '.doing')).toBe(true);
});

test('from_afar_a_raised_hand_is_one_bright_line', async () => {
  const world = await show([{ ...kai, hand: true, doing: '' }], [free()]);
  const name = tagOf(world, 'Kai Nowak');
  const color = (element: Element) => getComputedStyle(element).color;

  expect(shownAs(name, '.ask')).toBe('none');
  expect(name.getBoundingClientRect().height).toBeLessThan(20);
  expect(color(name.querySelector('.name')!)).toBe(color(document.body));
  await expect.element(named(/wartet auf dich/)).toBeInTheDocument();

  world.view.place = { level: 'room', room: 'pause' };
  // once the camera has come to rest
  await world.step(20);
  expect(shownAs(name, '.ask')).toBe('block');
});

test('on_a_walk_a_raised_hand_is_named_at_any_distance', async () => {
  const people = [person('calls', { hand: true }), person('talks')];
  const figures = [
    figure('ceo', 20, 29),
    figure('calls', 29, 29),
    figure('talks', 11, 29, 'Moin!'),
  ];
  const world = await show(people, figures, { place: { level: 'walk' } });
  const calls = tagOf(world, 'calls');

  expect(calls.classList.contains('shown')).toBe(true);
  expect(shownAs(calls, '.ask')).toBe('none');
  expect(tagOf(world, 'talks').classList.contains('shown')).toBe(false);
});

test('a_name_on_its_way_out_changes_size_in_place', async () => {
  setMotion(true);
  const one = free();
  const world = await show([kai], [one]);
  const name = tagOf(world, 'Kai Nowak');
  await world.step(30);

  const seen = await record(world, name, 10, (index) => {
    if (index !== 2) return;
    world.view.place = { level: 'room', room: 'media' };
    Object.assign(one, { speech: 'Drei Fragen sind noch offen.' });
  });

  for (const now of seen.filter((frame) => frame.o > 0)) {
    expect(Math.abs(now.x - seen[0]!.x)).toBeLessThanOrEqual(1);
    expect(Math.abs(now.y - seen[0]!.y)).toBeLessThanOrEqual(1);
  }
  expect(name.classList.contains('full')).toBe(false);
});

test('long_speech_is_left_out_in_the_overview_until_looked_at', async () => {
  const world = await show([kai], [figure('kai', 20, 29, 'a'.repeat(47))]);
  expect(world.container.querySelector('.speech')).toBeNull();

  world.view.hovered = 'kai';
  await world.step();
  expect(world.container.querySelector('.speech')).not.toBeNull();
});

test('rooms_are_named_from_above_only_and_can_be_picked', async () => {
  const world = await show([kai], [free()]);
  const pause = page.getByRole('button', { name: 'Pause', exact: true });
  await expect.poll(() => opacity(pause.element())).toBe('1');
  await pause.click();
  expect(world.picked).toEqual(['pause']);
  (document.activeElement as HTMLElement).blur();

  world.view.place = { level: 'room', room: 'pause' };
  await world.step();
  expect(opacity(pause.element())).toBe('0');
});

test('the_person_view_names_the_chosen_one_and_who_speaks', async () => {
  const people = [kai, person('other'), person('speaker')];
  const figures = [free(), figure('other', 26, 29), figure('speaker', 14, 29, 'Moin!')];
  const world = await show(people, figures, { place: { level: 'person', person: 'kai' } });
  const shown = (name: string) => tagOf(world, name).classList.contains('shown');

  expect([shown('Kai Nowak'), shown('other'), shown('speaker')]).toEqual([true, false, true]);
});

test('on_a_walk_only_people_nearby_are_named', async () => {
  const people = [person('near'), person('far')];
  const figures = [figure('ceo', 20, 29), figure('near', 23, 29), figure('far', 29, 29)];
  const world = await show(people, figures, { place: { level: 'walk' } });
  const shown = (name: string) => tagOf(world, name).classList.contains('shown');

  expect([shown('Du'), shown('near'), shown('far')]).toEqual([true, true, false]);
});

test('names_keep_out_of_the_covered_part', async () => {
  const one = free();
  const world = await show([kai], [one], {
    edges: { ...everywhere, right: 1440 - headOf(one).x },
  });

  expect(tagOf(world, 'Kai Nowak').classList.contains('shown')).toBe(false);
});

test('a_focused_name_behind_the_camera_stands_at_the_lower_edge', async () => {
  const world = await show([kai], [free()]);
  const name = tagOf(world, 'Kai Nowak');
  world.project = () => ({ x: 0, y: 0, depth: 2 });
  name.focus();
  await world.step();

  expect(opacity(name)).toBe('1');
  expect(painted(name).y).toBeCloseTo(900, 0);
  expect(painted(name).x).toBeCloseTo(720, 0);
});

test('arrows_with_a_modifier_stay_with_the_browser', async () => {
  await show([kai, person('mira', { role: 'backend' })], []);
  const first = named(/Kai/).element() as HTMLElement;
  first.focus();
  const event = new KeyboardEvent('keydown', {
    key: 'ArrowLeft',
    altKey: true,
    bubbles: true,
    cancelable: true,
  });
  first.dispatchEvent(event);

  expect(event.defaultPrevented).toBe(false);
  expect(document.activeElement).toBe(first);
});

test('an_update_keeps_the_names_as_they_stand', async () => {
  const world = await show([kai], [free()]);
  const name = tagOf(world, 'Kai Nowak');
  const before = painted(name);

  world.labels.update({ people: [{ ...kai, doing: 'Liest' }] } as unknown as OfficeState);
  await frames(2);

  expect(tagOf(world, 'Kai Nowak')).toBe(name);
  expect(painted(name)).toEqual(before);
  world.view.edges = covered;
  await world.step();
  expect(name.classList.contains('shown')).toBe(false);
});

test('somebody_who_leaves_takes_the_speech_along', async () => {
  const world = await show([kai], [figure('kai', 20, 29, 'Moin!')]);
  const kept = () => (world.labels as unknown as { attachments: Map<string, unknown> }).attachments;
  const before = kept().size;
  world.labels.update({ people: [] } as unknown as OfficeState);
  await frames(2);

  expect(world.labels.speech.size).toBe(0);
  expect(kept().size).toBe(before - 1);
});

test('unmounted_names_are_let_go', async () => {
  const one = free();
  const world = await show([kai], [one]);
  const name = tagOf(world, 'Kai Nowak');
  const before = name.style.transform;
  await world.screen.unmount();

  move(one, 30);
  await world.step();

  expect(name.style.transform).toBe(before);
  expect(world.labels.speech.size).toBe(0);
});

test('arrows_follow_the_team_of_an_unknown_role', async () => {
  const writer = person('writer', { team: 'Qualität' });
  const paul = person('paul', { role: 'tester' });
  await show([kai, writer, paul], []);
  const button = (name: RegExp) => named(name).element() as HTMLElement;

  button(/writer/).focus();
  document.activeElement!.dispatchEvent(
    new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }),
  );

  expect(document.activeElement).toBe(button(/paul/));
});

test('every_name_has_the_id_of_its_person', async () => {
  const world = await show([kai], [free()]);

  expect(tagOf(world, 'Kai Nowak').id).toBe('person-kai');
});

test('a_bubble_comes_only_after_the_names_have_given_way', async () => {
  setMotion(true);
  const one = free();
  const world = await show([kai], [one]);
  await world.step(10);

  Object.assign(one, { speech: 'Moin!' });
  await world.step(3);
  const bubble = world.container.querySelector('.speech')!;
  expect(Number(opacity(bubble))).toBeLessThan(0.05);
  await world.step(20);
  expect(Number(opacity(bubble))).toBe(1);
});

test('two_neighbours_who_speak_do_not_take_turns', async () => {
  setMotion(true);
  const first = figure('kai', 20, 29, 'Drei Fragen sind noch offen.');
  const second = figure('other', 20.4, 28.6);
  const world = await show([kai, person('other')], [first, second]);
  const names = ['Kai Nowak', 'other'].map((name) => tagOf(world, name));
  const changes = [0, 0];
  let were = names.map((name) => name.classList.contains('shown'));
  for (let frame = 0; frame < 300; frame += 1) {
    if (frame === 40) Object.assign(second, { speech: 'Ich schaue mir das gleich an.' });
    await world.frame();
    const are = names.map((name) => name.classList.contains('shown'));
    are.forEach((shown, index) => (changes[index]! += Number(shown !== were[index])));
    were = are;
  }

  expect(Math.max(...changes)).toBeLessThanOrEqual(1);
});

test('a_name_at_the_edge_fades_where_it_stood', async () => {
  setMotion(true);
  // waiting, so it is pushed into the picture
  const one = figure('kai', -0.6, 29);
  const world = await show([{ ...kai, hand: true }], [one]);
  const name = tagOf(world, 'Kai Nowak');
  await world.step(30);
  const pushed = painted(name).x - headOf(one).x;
  expect(pushed).toBeGreaterThan(10);

  const seen = await record(world, name, 8, (index) => {
    if (index === 2) move(one, -3);
  });

  const fading = seen.slice(4).filter((now) => now.o > 0.05);
  expect(fading.length).toBeGreaterThan(0);
  for (const now of fading) expect(Math.abs(now.x - headOf(one).x - pushed)).toBeLessThan(2);
});

test('everybody_who_waits_is_named', async () => {
  const ids = ['kai', 'jonas', 'nadja'];
  const people = ids.map((id) => person(id, { hand: true }));
  const figures = ids.map((id, index) => figure(id, 20 + index / 10, 29 - index / 5));
  const world = await show(people, [...figures, figure('ceo', 20, 27.8)]);
  await world.step(20);

  for (const name of [...ids, 'Du'])
    expect(tagOf(world, name).classList.contains('shown'), name).toBe(true);
  expect(readTogether(world.container)).toBe(0);
});

test('boxes_keep_their_size_while_the_camera_moves', async () => {
  setMotion(true);
  const place = { level: 'room', room: 'pause' } as const;
  const people = [kai, person('boss', { role: 'cto', doing: 'Liest' })];
  const world = await show(people, [free(), figure('boss', 27, 29)], { place });
  await world.step(150);
  const names = ['Kai Nowak', 'boss'].map((name) => tagOf(world, name));
  const sizes = () => names.map((name) => `${name.offsetWidth}x${name.offsetHeight}`).join(' ');
  const before = sizes();

  // the camera draws back and everybody comes closer together
  for (let frame = 1; frame < 100; frame += 1) {
    const closer = 1 - frame / 130;
    world.project = (point) => ({ ...project(point), x: 720 + (project(point).x - 720) * closer });
    await world.frame();
    if (names.every((name) => name.classList.contains('shown'))) expect(sizes()).toBe(before);
  }
});

test('in_the_dots_a_name_stands_on_the_same_glass', async () => {
  const ground = async (id: 'solid' | 'dots') => {
    const world = await show([kai], [free()], { id, place: { level: 'room', room: 'pause' } });
    const card = getComputedStyle(tagOf(world, 'Kai Nowak').querySelector('.card')!);
    const seen = [card.backgroundColor, card.paddingTop, card.paddingLeft];
    await world.screen.unmount();
    return seen;
  };

  expect(await ground('dots')).toEqual(await ground('solid'));
});

test.for(['room', 'person'] as const)(
  'a_box_that_grows_does_not_make_its_name_hop %s',
  async (level) => {
    setMotion(true);
    const world = await show([{ ...kai, hand: level === 'room' }], [free()]);
    const name = tagOf(world, 'Kai Nowak');
    await world.step(30);
    const height = () => name.getBoundingClientRect().height;
    const before = height();

    world.view.place = level === 'room' ? { level, room: 'pause' } : { level, person: 'kai' };
    const line = name.querySelector('.name')!;
    const tops: number[] = [];
    await record(world, name, 90, () => tops.push(line.getBoundingClientRect().top));

    expect(height()).toBeGreaterThan(before + 10);
    // the padding of the box and no more
    const steps = tops.slice(1).map((top, index) => Math.abs(top - tops[index]!));
    expect(Math.max(...steps)).toBeLessThan(8);
  },
);

test('a_newcomer_never_blinks_beside_a_box_that_grows', async () => {
  setMotion(true);
  const people = [person('calls', { hand: true }), person('comes')];
  const figures = [figure('calls', 20, 29), figure('comes', 21.6, 27.9)];
  const world = await show(people, figures);
  const comes = tagOf(world, 'comes');
  world.project = (point) => (point.x > 21 ? { x: 0, y: 0, depth: 2 } : project(point));
  await world.step(120);
  expect(comes.classList.contains('shown')).toBe(false);

  world.project = project;
  world.view.place = { level: 'room', room: 'pause' };
  const seen = await record(world, comes, 150);

  const fell = seen.slice(1).filter((now, index) => now.o < seen[index]!.o - 0.01);
  expect(fell).toHaveLength(0);
});

test('the_wait_is_not_said_twice', async () => {
  const asking = { ...kai, hand: true, doing: 'Wartet auf deine Zustimmung' };
  const world = await show([asking], [free()], { place: { level: 'person', person: 'kai' } });
  const name = tagOf(world, 'Kai Nowak');
  expect(visible(name, '.doing')).toBe(true);
  expect(shownAs(name, '.ask')).toBe('none');
  await world.screen.unmount();

  const quiet = await show([{ ...asking, doing: '' }], [free()], {
    place: { level: 'person', person: 'kai' },
  });
  expect(shownAs(tagOf(quiet, 'Kai Nowak'), '.ask')).toBe('block');
});

test('a_told_box_says_the_wait_once', async () => {
  const asking = { ...kai, hand: true, doing: 'Wartet auf deine Zustimmung' };
  const world = await show([asking], [free()], { place: { level: 'room', room: 'pause' } });
  const name = tagOf(world, 'Kai Nowak');
  await world.step(40);

  expect(name.classList.contains('told')).toBe(true);
  expect(shownAs(name, '.ask')).toBe('none');
});
