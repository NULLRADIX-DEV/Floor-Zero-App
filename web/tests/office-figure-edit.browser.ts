import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import App from '../src/App.svelte';
import { CallProblem } from '../src/api/call';
import { live, type Live } from '../src/api/live.svelte';
import { spoken } from '../src/frame/announce.svelte';
import type { FigureView } from '../src/api/types.gen';
import { layout } from '../src/frame/layout.svelte';
import { setMotion, timing } from '../src/motion/timing';
import { OfficeFeed } from '../src/office/feed/feed.svelte';
import { lookRanges, standardLook } from '../src/office/figure/look';
import { mountOffice } from '../src/office/mount';
import type { Office, ViewId } from '../src/office/office';
import { officeControls } from '../src/office/ui/officeState.svelte';
import { ceoId, type FigureLook, type OfficeState } from '../src/office/state';
import { sampleCompany, type Company } from '../src/sample/company';
import { openOfficeStage, type OfficeStage } from '../src/stage/officeStage';
import type { MountStage } from '../src/stage/stage';
import { panel } from '../src/views/figure';
import { changeFigure, changing, FigureDraft, withTried } from '../src/views/figure/draft.svelte';
import { forgetLastClick } from './support/clicks';
import { calm, frames } from './support/frames';
import { heldClock } from './support/heldClock';
import { pushingSample } from './support/pushing';
import { silentSource } from './support/viewLooks';

const kai = '00000000-0000-4000-8001-000000000003';
const ruben = '00000000-0000-4000-8001-000000000002';
const kaisStandard = standardLook(kai, 'allrounder');
const another: FigureLook = { ...kaisStandard, hair: 'bun', top: 'blazer' };

let disconnect = () => {};

beforeEach(async () => {
  await page.viewport(1440, 900);
  forgetLastClick();
});

afterEach(() => {
  vi.restoreAllMocks();
  disconnect();
  layout.close();
  live.stop();
  officeControls.restore({ view: 'solid', streams: true });
  officeControls.moved({ level: 'overview' });
});

const stored = (id: string, look: FigureLook): FigureView => ({ id, partnerId: null, look });

function company(figure?: FigureView): Company {
  const sample = sampleCompany();
  sample.flows.moments = [];
  if (figure)
    sample.sections.figures = [
      ...sample.sections.figures.filter(({ id }) => id !== figure.id),
      figure,
    ];
  return sample;
}

function saving(of: Company, answer = () => ({})) {
  const seen = vi.fn(answer);
  of.calls['figures.save'] = seen;
  return seen;
}

// the feed of the office, with the tried look laid over the stored figures
function watched(): OfficeState[] {
  const states: OfficeState[] = [];
  const previewing = {
    section: (name: 'figures') =>
      name === 'figures' ? withTried(live.section(name)) : live.section(name),
    onFlow: live.onFlow.bind(live),
    get fresh() {
      return live.fresh;
    },
  } as unknown as Live;
  const office = { update: (state: OfficeState) => states.push(state), tell: () => {} };
  disconnect = new OfficeFeed(previewing, () => new Date()).connect(office as unknown as Office);
  return states;
}

async function open(id: string = kai, of: Company = company()) {
  const { source, push } = pushingSample(of);
  live.start(source);
  await render(App, { panels: [panel], office: null });
  await expect.poll(() => live.section('people').size).toBeGreaterThan(0);
  changeFigure(id);
  await expect.element(sheet()).toBeVisible();
  await calm();
  return { push };
}

const sheet = () => page.getByRole('region', { name: 'Figur ändern' });
const group = (name: string) => sheet().getByRole('radiogroup', { name, exact: true });
const chip = (of: string, name: string) => group(of).getByRole('radio', { name, exact: true });
const slider = (name: string) => sheet().getByRole('slider', { name, exact: true });
const button = (name: string) => sheet().getByRole('button', { name, exact: true });
const pause = (milliseconds: number) => new Promise((done) => setTimeout(done, milliseconds));

function drag(name: string, value: number): void {
  const input = slider(name).element() as HTMLInputElement;
  input.value = String(value);
  input.dispatchEvent(new Event('input', { bubbles: true }));
}

const kaiOf = (state: OfficeState) => state.people.find(({ id }) => id === kai)!.look;

test('every_part_of_a_look_can_be_chosen', async () => {
  const of = company();
  const save = saving(of);
  await open(kai, of);
  await expect.element(sheet()).toMatchTextContent(/Kai Nowak/);

  const chips = {
    Haare: ['Kurz', 'Lang', 'Locken', 'Dutt', 'Zopf', 'Kappe', 'Kopftuch', 'Glatze'],
    Kleidung: ['Hemd', 'T-Shirt', 'Hoodie', 'Pullover', 'Sakko'],
    Extra: ['Nichts', 'Brille', 'Bart', 'Kopfhörer'],
  };
  for (const [name, options] of Object.entries(chips))
    for (const option of options) {
      await chip(name, option).click();
      await expect.element(chip(name, option)).toBeChecked();
    }

  const sliders = [
    ['Haarfarbe', lookRanges.hairTone, 'sehr hell'],
    ['Haut', lookRanges.skin, 'sehr hell'],
    ['Ton der Kleidung', lookRanges.cloth, 'sehr hell'],
    ['Statur', lookRanges.width, 'sehr breit'],
  ] as const;
  for (const [name, { from, to }, most] of sliders) {
    await expect.element(slider(name)).toHaveAttribute('min', String(from));
    await expect.element(slider(name)).toHaveAttribute('max', String(to));
    drag(name, to);
    await expect
      .element(slider(name))
      .toHaveAttribute('aria-valuetext', expect.stringContaining(most));
  }
  await button('Speichern').click();

  await expect
    .poll(() => save.mock.calls)
    .toEqual([
      [
        {
          id: kai,
          look: {
            hair: 'bald',
            hairTone: lookRanges.hairTone.to,
            skin: lookRanges.skin.to,
            cloth: lookRanges.cloth.to,
            width: lookRanges.width.to,
            top: 'blazer',
            extra: 'phones',
          },
        },
      ],
    ]);
  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);
});

test('change_shows_on_the_figure', async () => {
  await open();
  setMotion(true);
  const states = watched();
  await expect.poll(() => states.length).toBeGreaterThan(0);

  await chip('Haare', 'Glatze').click();
  expect(kaiOf(states.at(-1)!).hair).toBe(kaisStandard.hair);

  await expect.poll(() => kaiOf(states.at(-1)!).hair).toBe('bald');
});

test('many_quick_changes_build_one_body', async () => {
  await open();
  setMotion(true);
  const states = watched();
  await expect.poll(() => states.length).toBeGreaterThan(0);
  const clock = heldClock();
  const built = () => new Set(states.map((state) => JSON.stringify(kaiOf(state)))).size;

  for (let step = 0; step < 12; step += 1) {
    drag('Statur', (92 + step) / 100);
    await frames(1);
  }
  clock.pass(timing().quick - 1);
  await frames(2);
  expect(built()).toBe(1);
  clock.pass(1);
  await frames(2);
  clock.stop();

  expect(built()).toBe(2);
  expect(kaiOf(states.at(-1)!).width).toBe(1.03);
});

test('closing_brings_the_stored_look_back', async () => {
  await open(kai, company(stored(kai, another)));
  const states = watched();
  await chip('Haare', 'Glatze').click();
  await expect.poll(() => kaiOf(states.at(-1)!).hair).toBe('bald');

  layout.closeSheet();

  await expect.poll(() => kaiOf(states.at(-1)!)).toEqual(another);
  expect(changing.tried).toBeUndefined();
});

test('standard_look_can_be_restored', async () => {
  const of = company(stored(kai, another));
  const save = saving(of);
  await open(kai, of);
  await expect.element(chip('Haare', 'Dutt')).toBeChecked();

  await button('Zurück zur Vorgabe').click();

  await expect.poll(() => save.mock.calls).toEqual([[{ id: kai, look: null }]]);
  await expect.element(chip('Haare', 'Locken')).toBeChecked();
  await expect.element(chip('Kleidung', 'Hoodie')).toBeChecked();
});

test('failed_saving_keeps_the_choice', async () => {
  const of = company();
  let broken = true;
  const save = saving(of, () => {
    if (broken) throw new CallProblem('failed');
    return {};
  });
  await open(kai, of);
  const states = watched();
  await chip('Haare', 'Glatze').click();

  await button('Speichern').click();

  await expect
    .element(sheet().getByRole('alert'))
    .toHaveTextContent('Nicht gespeichert. Versuch es noch einmal.');
  await expect.element(chip('Haare', 'Glatze')).toBeChecked();
  await expect.poll(() => kaiOf(states.at(-1)!).hair).toBe('bald');

  broken = false;
  await button('Speichern').click();

  await expect.element(sheet().getByRole('alert')).not.toBeInTheDocument();
  expect(save).toHaveBeenCalledTimes(2);
});

test('ceo_can_change_himself', async () => {
  const of = company();
  const save = saving(of);
  await open(ceoId, of);
  const states = watched();
  await expect.element(sheet()).toMatchTextContent(/Deine Figur/);

  await chip('Haare', 'Lang').click();
  await expect.poll(() => states.at(-1)!.ceo.hair).toBe('long');
  await button('Speichern').click();

  await expect
    .poll(() => save.mock.calls)
    .toEqual([[{ id: ceoId, look: { ...standardLook(ceoId, ceoId), hair: 'long' } }]]);
});

test('change_from_elsewhere_does_not_overwrite', async () => {
  const { push } = await open();
  const news = () => sheet().getByText('Auf einem anderen Gerät geändert.');
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);
  // the own save coming back is no news
  const saved = stored(kai, { ...kaisStandard, hair: 'bald' });
  push({ name: 'figures', items: [saved], removed: [] });
  await frames(2);
  await expect.element(news()).not.toBeInTheDocument();

  push({ name: 'figures', items: [stored(kai, another)], removed: [] });
  const busy = { ...live.section('people').get(kai)!, doing: 'Schreibt Tests' };
  push({ name: 'people', items: [busy], removed: [] });

  await expect.element(news()).toBeVisible();
  await expect.element(chip('Haare', 'Glatze')).toBeChecked();
  await button('Übernehmen').click();
  await expect.element(chip('Haare', 'Dutt')).toBeChecked();
  await expect.element(news()).not.toBeInTheDocument();
  expect(changing.tried).toBeUndefined();
});

test('sheet_works_with_the_keyboard', async () => {
  const of = company();
  const save = saving(of);
  await open(kai, of);

  await userEvent.tab();
  await userEvent.tab();
  await expect.element(chip('Haare', 'Locken')).toHaveFocus();
  await userEvent.keyboard('{ArrowRight}');
  await expect.element(chip('Haare', 'Dutt')).toBeChecked();
  await userEvent.tab();
  await expect.element(slider('Haarfarbe')).toHaveFocus();
  await userEvent.keyboard('{End}');
  for (let step = 0; step < 6; step += 1) await userEvent.tab();
  await expect.element(button('Speichern')).toHaveFocus();
  await userEvent.keyboard('{Enter}');

  await expect
    .poll(() => save.mock.calls[0])
    .toMatchObject([{ look: { hair: 'bun', hairTone: lookRanges.hairTone.to } }]);
  await userEvent.keyboard('{Escape}');
  await expect.element(sheet()).not.toBeInTheDocument();
});

const kaisName = 'Kai Nowak';
const another2: FigureLook = { ...kaisStandard, hair: 'long' };
const news = () => sheet().getByText('Auf einem anderen Gerät geändert.');
const figures = (look: FigureLook, partnerId: string | null = null) =>
  ({ name: 'figures', items: [{ id: kai, partnerId, look }], removed: [] }) as const;
const hairOf = (state: OfficeState, id: string) =>
  state.people.find((person) => person.id === id)!.look.hair;
const focusedButton = () => expect.element(button('Speichern')).toHaveFocus();

// a save that answers when the test says so
function held() {
  const of = company();
  const answers: { done: () => void; fail: () => void }[] = [];
  const save = vi.fn(
    () =>
      new Promise<object>((done, fail) =>
        answers.push({ done: () => done({}), fail: () => fail(new CallProblem('failed')) }),
      ),
  );
  of.calls['figures.save'] = save as unknown as () => object;
  return { of, save, answers };
}

test('the_tried_look_can_be_posted_to_the_worker', async () => {
  await open();
  const tried = () => withTried(live.section('figures')).get(kai)?.look;
  await chip('Haare', 'Glatze').click();
  await expect.poll(() => tried()?.hair).toBe('bald');

  expect(structuredClone(tried())).toEqual({ ...kaisStandard, hair: 'bald' });
});

test('the_tried_look_keeps_the_partner', async () => {
  const of = company();
  of.sections.figures = [
    ...of.sections.figures.filter(({ id }) => id !== kai),
    { id: kai, partnerId: 'a-partner', look: null },
  ];
  await open(kai, of);
  await chip('Haare', 'Glatze').click();

  await expect.poll(() => withTried(live.section('figures')).get(kai)?.look?.hair).toBe('bald');
  expect(withTried(live.section('figures')).get(kai)!.partnerId).toBe('a-partner');
});

test('a_second_save_waits_for_the_first', async () => {
  const { of, save } = held();
  await open(kai, of);
  const draft = new FigureDraft(kai, 'allrounder');

  void draft.save();
  void draft.save();

  expect(save).toHaveBeenCalledTimes(1);
});

test('standard_cannot_be_asked_for_during_a_save', async () => {
  const { of, save, answers } = held();
  await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();

  await expect.element(button('Zurück zur Vorgabe')).toHaveAttribute('aria-busy', 'true');
  (button('Zurück zur Vorgabe').element() as HTMLElement).click();
  await frames(2);
  await expect.element(chip('Haare', 'Glatze')).toBeChecked();
  answers[0]!.done();

  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);
  expect(save).toHaveBeenCalledTimes(1);
});

test('a_change_during_a_save_is_not_called_saved', async () => {
  const { of, answers } = held();
  await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  await chip('Haare', 'Lang').click();
  answers[0]!.done();

  await expect.element(button('Speichern')).not.toHaveAttribute('aria-busy');
  await expect.element(sheet()).not.toMatchTextContent(/Gespeichert\./);
});

test('an_edit_takes_away_what_was_said_about_the_save', async () => {
  const { of, answers } = held();
  await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  answers[0]!.done();
  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);
  await chip('Haare', 'Lang').click();
  await expect.element(sheet()).not.toMatchTextContent(/Gespeichert\./);

  await button('Speichern').click();
  answers[1]!.fail();
  await expect.element(sheet().getByRole('alert')).toBeVisible();
  await chip('Haare', 'Kurz').click();
  await expect.element(sheet().getByRole('alert')).not.toBeInTheDocument();
});

test('standard_is_off_when_the_figure_is_standard', async () => {
  await open();
  await expect.element(button('Zurück zur Vorgabe')).toBeDisabled();
});

test('a_person_who_leaves_takes_the_tried_look_along', async () => {
  const { push } = await open();
  await chip('Haare', 'Glatze').click();
  await expect.poll(() => changing.tried?.hair).toBe('bald');

  push({ name: 'people', items: [], removed: [kai] });

  await expect.element(sheet()).toMatchTextContent(/Diese Person ist nicht mehr da\./);
  expect(changing.tried).toBeUndefined();
});

test('another_person_never_wears_the_tried_look', async () => {
  await open();
  const states = watched();
  await chip('Haare', 'Glatze').click();
  await expect.poll(() => hairOf(states.at(-1)!, kai)).toBe('bald');
  const ruben = [...live.section('people').keys()].find((id) => id !== kai)!;
  const before = hairOf(states.at(-1)!, ruben);
  const seen = states.length;

  changeFigure(ruben);
  await frames(3);

  expect(states.slice(seen).map((state) => hairOf(state, ruben))).not.toContain('bald');
  expect(hairOf(states.at(-1)!, ruben)).toBe(before);
  expect(hairOf(states.at(-1)!, kai)).toBe(kaisStandard.hair);
});

test('closing_during_a_save_keeps_the_look_until_the_answer', async () => {
  const { of, answers } = held();
  await open(kai, of);
  const states = watched();
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  await chip('Haare', 'Lang').click();

  layout.closeSheet();
  await expect.element(sheet()).not.toBeInTheDocument();

  expect(hairOf(states.at(-1)!, kai)).toBe('bald');
  answers[0]!.done();
  await expect.poll(() => hairOf(states.at(-1)!, kai)).toBe(kaisStandard.hair);
  expect(spoken.text).not.toContain('nicht gespeichert');
});

test('a_failure_after_closing_is_told_and_the_choice_is_kept', async () => {
  const { of, answers } = held();
  await open(kai, of);
  const states = watched();
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  layout.closeSheet();
  await expect.element(sheet()).not.toBeInTheDocument();

  answers[0]!.fail();

  await expect.poll(() => spoken.text).toBe(`Die Figur von ${kaisName} wurde nicht gespeichert.`);
  await expect.poll(() => hairOf(states.at(-1)!, kai)).toBe(kaisStandard.hair);
  changeFigure(kai);
  await expect.element(sheet().getByRole('alert')).toBeVisible();
  await expect.element(chip('Haare', 'Glatze')).toBeChecked();
  await expect.poll(() => hairOf(states.at(-1)!, kai)).toBe('bald');

  layout.closeSheet();
  await expect.element(sheet()).not.toBeInTheDocument();
  changeFigure(kai);
  await expect.element(chip('Haare', 'Locken')).toBeChecked();
});

test('reopening_during_a_save_shows_what_was_sent', async () => {
  const { of, answers } = held();
  const { push } = await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  layout.closeSheet();
  await expect.element(sheet()).not.toBeInTheDocument();

  changeFigure(kai);
  await expect.element(chip('Haare', 'Glatze')).toBeChecked();
  answers[0]!.done();
  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);
  push(figures({ ...kaisStandard, hair: 'bald' }));
  await frames(2);
  await expect.element(news()).not.toBeInTheDocument();
});

test('an_own_save_is_no_change_from_elsewhere_before_it_arrives', async () => {
  const { of, answers } = held();
  await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  answers[0]!.done();

  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);
  await expect.element(news()).not.toBeInTheDocument();
});

test('going_back_on_another_device_is_told', async () => {
  const { of, answers } = held();
  const { push } = await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  answers[0]!.done();
  push(figures({ ...kaisStandard, hair: 'bald' }));
  await frames(2);

  push(figures(kaisStandard));

  await expect.element(news()).toBeVisible();
  await button('Übernehmen').click();
  await focusedButton();
  await expect.element(chip('Haare', 'Locken')).toBeChecked();
});

test('a_choice_made_while_the_save_arrives_stays_quiet', async () => {
  const { of, answers } = held();
  const { push } = await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  await chip('Haare', 'Lang').click();

  push(figures({ ...kaisStandard, hair: 'bald' }));
  await frames(2);

  await expect.element(news()).not.toBeInTheDocument();
  answers[0]!.done();
});

test('two_saves_in_a_row_stay_quiet', async () => {
  const { of, answers } = held();
  const { push } = await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  answers[0]!.done();
  await chip('Haare', 'Lang').click();
  await button('Speichern').click();
  answers[1]!.done();
  await expect.element(sheet()).toMatchTextContent(/Gespeichert\./);

  push(figures({ ...kaisStandard, hair: 'bald' }));
  await frames(2);
  await expect.element(news()).not.toBeInTheDocument();
  push(figures(another2));
  await frames(2);
  await expect.element(news()).not.toBeInTheDocument();
});

test('a_change_from_elsewhere_is_not_taken_during_a_save', async () => {
  const { of, answers } = held();
  const { push } = await open(kai, of);
  await chip('Haare', 'Glatze').click();
  await button('Speichern').click();
  push(figures(another));
  await expect.element(button('Übernehmen')).toHaveAttribute('aria-busy', 'true');
  answers[0]!.done();
});

test('restoring_the_standard_moves_the_focus_to_save', async () => {
  const of = company(stored(kai, another));
  saving(of);
  await open(kai, of);

  await button('Zurück zur Vorgabe').click();

  await focusedButton();
});

test('nothing_is_missing_before_the_first_data', async () => {
  // the counter outlives the tests before
  live.fresh = 0;
  live.start(silentSource);
  await render(App, { panels: [panel], office: null });
  changeFigure(kai);

  await expect.element(sheet()).toMatchTextContent(/Lädt/);
  await expect.element(sheet()).not.toMatchTextContent(/nicht mehr da/);
});

test('every_step_of_a_slider_has_its_own_text', async () => {
  await open();
  const text = () => slider('Haut').element().getAttribute('aria-valuetext');
  drag('Haut', lookRanges.skin.from);
  await expect.poll(text).toBe('sehr dunkel, 0 %');
  const seen = new Set([text()]);
  drag('Haut', (lookRanges.skin.from * 100 + 5) / 100);
  await expect.poll(() => seen.has(text())).toBe(false);
});

test('a_value_below_the_range_still_has_a_word', async () => {
  await open(kai, company(stored(kai, { ...kaisStandard, skin: 0 })));
  await expect.element(slider('Haut')).toHaveAttribute('aria-valuetext', 'sehr dunkel, 0 %');
});

// the app with the real office and its worker behind the sheet, the camera at the figure
async function openInTheOffice(view: ViewId, id: string) {
  officeControls.restore({ view, streams: true });
  let stage: OfficeStage | undefined;
  const ready = vi.fn();
  const mount: MountStage = (host) => {
    stage = openOfficeStage(mountOffice, host, false, { ready, failed: vi.fn(), picked: vi.fn() });
    return { ...stage, update: () => {} };
  };
  live.start(pushingSample(company()).source);
  await render(App, { panels: [panel], mount });
  await expect.poll(() => ready.mock.calls.length, { timeout: 30_000 }).toBeGreaterThan(0);
  changeFigure(id);
  officeControls.go({ level: 'person', person: id });
  await expect.element(sheet()).toBeVisible();
  return () => stage!.where({ kind: 'person', id });
}

// the pixels of the page where the figure stands
async function pixels(box: DOMRect): Promise<Uint8ClampedArray> {
  const picture = new Image();
  picture.src = `data:image/png;base64,${await page.screenshot({ save: false })}`;
  await picture.decode();
  const scale = picture.width / window.innerWidth;
  const canvas = new OffscreenCanvas(box.width, box.height);
  const context = canvas.getContext('2d')!;
  const { x, y, width, height } = box;
  const source = [x * scale, y * scale, width * scale, height * scale] as const;
  context.drawImage(picture, ...source, 0, 0, width, height);
  return context.getImageData(0, 0, canvas.width, canvas.height).data;
}

function shareChanged(one: Uint8ClampedArray, other: Uint8ClampedArray): number {
  let changed = 0;
  for (let at = 0; at < one.length; at += 4) if (Math.abs(one[at]! - other[at]!) > 24) changed += 1;
  return changed / (one.length / 4);
}

// where the figure stands once the camera has arrived
async function settled(where: () => DOMRect | null): Promise<DOMRect> {
  let last = '';
  await expect
    .poll(
      async () => {
        await pause(300);
        const now = JSON.stringify(where());
        const rests = now !== 'null' && now === last;
        last = now;
        return rests;
      },
      { timeout: 20_000 },
    )
    .toBe(true);
  return where()!;
}

// the picture once it has stopped changing
async function still(box: DOMRect): Promise<Uint8ClampedArray> {
  let last = await pixels(box);
  await expect
    .poll(
      async () => {
        await pause(300);
        const now = await pixels(box);
        const moved = shareChanged(last, now);
        last = now;
        return moved;
      },
      { timeout: 20_000 },
    )
    .toBeLessThan(0.002);
  return last;
}

test.for([
  ['solid', 'a person', ruben],
  ['solid', 'the ceo', ceoId],
  ['dots', 'a person', ruben],
  ['dots', 'the ceo', ceoId],
] as const)(
  'preview_shows_on_the_figure_in_the_real_office %s %s',
  { timeout: 90_000 },
  async ([view, , id]) => {
    const warned = vi.spyOn(console, 'warn');
    const posted = vi.spyOn(Worker.prototype, 'postMessage');
    const where = await openInTheOffice(view, id);
    const box = await settled(where);
    const before = await still(box);
    // the fields of the sheet change too, they must not count
    expect(box.left).toBeGreaterThan(sheet().element().getBoundingClientRect().right);

    await chip('Haare', 'Glatze').click();
    const { from, to } = lookRanges.cloth;
    const shown = (slider('Ton der Kleidung').element() as HTMLInputElement).valueAsNumber;
    const cloth = shown > (from + to) / 2 ? from : to;
    drag('Ton der Kleidung', cloth);

    await expect
      .poll(async () => shareChanged(before, await pixels(box)), { timeout: 20_000 })
      .toBeGreaterThan(0.03);
    await still(box);
    const built = posted.mock.calls
      .map(([message]) => (message as { job: { type: string; seedKey?: string } }).job)
      .filter((job) => job.type === 'figure');
    expect(built.at(-1)).toMatchObject({
      seedKey: expect.anything(),
      look: { hair: 'bald', cloth },
    });
    expect(warned).not.toHaveBeenCalled();
  },
);
