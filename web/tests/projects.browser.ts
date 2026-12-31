import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { render } from 'vitest-browser-svelte';
import { page, userEvent } from 'vitest/browser';
import '../src/look/base.css';
import { CallProblem } from '../src/api/call';
import { live } from '../src/api/live.svelte';
import type { PreviewView } from '../src/api/types.gen';
import { setMotion } from '../src/motion/timing';
import { emptyCompany, sampleCompany, type Company } from '../src/sample/company';
import SheetHost from '../src/frame/SheetHost.svelte';
import { layout } from '../src/frame/layout.svelte';
import { panel } from '../src/views/projects';
import { forgetLastClick, setGuard } from './support/clicks';
import { pick, start } from './support/runningCompany';
import { calm } from './support/frames';
import { held } from './support/held';

beforeEach(async () => {
  await page.viewport(640, 900);
  setGuard(0);
  forgetLastClick();
});

afterEach(() => {
  setGuard(undefined);
  layout.closeSheet();
  live.stop();
});

async function show(): Promise<void> {
  layout.panels = [panel];
  layout.openPanel(panel.id);
  await render(SheetHost);
}

const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });
const text = (content: string | RegExp) => page.getByText(content);

async function openProject(company: Company, name: string) {
  start(company);
  await show();
  await pick(new RegExp(name));
  await calm();
}

test('no_project_leads_to_the_folders', async () => {
  start(emptyCompany());
  await show();

  await expect
    .element(text('Hier stehen deine Projekte, sobald Floor Zero deine Projektordner kennt.'))
    .toBeVisible();
  await expect.element(button('Ordner eintragen')).toBeVisible();
});

test('list_shows_open_orders', async () => {
  start(sampleCompany());
  await show();

  await expect
    .element(page.getByRole('listitem').filter({ hasText: 'acme/docs' }))
    .toMatchTextContent(/2 offene Aufträge/);
});

test('paused_project_says_so', async () => {
  const company = sampleCompany();
  const pause = vi.fn(() => ({}));
  company.calls['projects.pause'] = pause;
  start(company);
  await show();
  await expect
    .element(page.getByRole('listitem').filter({ hasText: 'acme/docs' }))
    .toMatchTextContent(/Pausiert/);

  await pick(/acme\/docs/);
  await expect.element(text('Pausiert').last()).toBeVisible();
  await button('Fortsetzen').click();
  await expect.poll(() => pause.mock.lastCall?.[0 as never]).toMatchObject({ paused: false });
});

test('project_on_the_other_device_says_so', async () => {
  const company = sampleCompany();
  company.sections.projects[0] = { ...company.sections.projects[0]!, here: false };
  await openProject(company, 'acme/shop');

  await expect.element(text('Liegt auf dem anderen Gerät. Aufträge laufen dort.')).toBeVisible();
});

test('project_shows_orders_changes_plans_and_preview', async () => {
  await openProject(sampleCompany(), 'acme/shop');

  await expect
    .element(page.getByRole('list', { name: 'Offene Aufträge' }))
    .toMatchTextContent('Tests für die Summe schreiben');
  await expect
    .element(page.getByRole('list', { name: 'Letzte Änderungen' }))
    .toMatchTextContent('Hilfetext ergänzen');
  await expect
    .element(page.getByRole('list', { name: 'Pläne' }))
    .toMatchTextContent('Summe einer CSV-Spalte');
  await expect.element(text('Testseite des Shops')).toBeVisible();
});

function withoutWorkflow(): Company {
  const company = sampleCompany();
  const get = company.calls['projects.get'];
  company.calls['projects.get'] = (request) => ({
    ...get(request),
    delivery: { workflow: null, environment: null, afterEveryChange: true },
  });
  return company;
}

test('delivery_without_a_workflow_is_off', async () => {
  await openProject(withoutWorkflow(), 'acme/shop');
  const automatic = page.getByRole('switch', {
    name: 'Nach jeder Übernahme von selbst ausliefern',
  });

  await expect.element(automatic).toBeDisabled();
  await expect.element(automatic).not.toBeChecked();
  await page.getByRole('textbox', { name: 'Name des Ablaufs' }).fill('release.yml');
  await expect.element(automatic).toBeEnabled();
});

test('delivery_is_saved_and_problems_stand_at_the_field', async () => {
  const company = sampleCompany();
  const save = vi.fn(() => ({
    problems: [{ field: 'workflow', entry: null, text: 'Diesen Ablauf gibt es nicht.' }],
    needsApply: false,
  }));
  company.calls['projects.save'] = save;
  await openProject(company, 'acme/shop');
  await button('Speichern').click();

  await expect.element(text('Diesen Ablauf gibt es nicht.')).toBeVisible();
  await expect.element(text('Gespeichert.')).not.toBeInTheDocument();
  expect(save.mock.lastCall![0 as never]).toMatchObject({
    delivery: { workflow: 'release.yml', environment: 'Test', afterEveryChange: false },
  });
});

test('nothing_loaded_is_not_no_project', async () => {
  const company = emptyCompany();
  company.sections.host = [{ ...company.sections.host[0]!, phase: 'noDatabase' }];
  start(company);
  await show();

  await expect.element(text('Noch nichts geladen.')).toBeVisible();
  expect(button('Ordner eintragen').query()).toBeNull();
});

function withPreview(changes: Partial<PreviewView>): Company {
  const company = sampleCompany();
  const get = company.calls['projects.get'];
  company.calls['projects.get'] = (request) => {
    const answer = get(request);
    return { ...answer, lastPreview: { ...answer.lastPreview!, ...changes } };
  };
  return company;
}

test('a_preview_that_cannot_be_shown_has_no_button', async () => {
  await openProject(withPreview({ kind: 'text' }), 'acme/shop');

  await expect.element(text('Testseite des Shops')).toBeVisible();
  await expect.element(button('Ansehen')).not.toBeInTheDocument();
});

test('a_preview_on_the_other_device_names_it', async () => {
  await openProject(withPreview({ here: false, device: 'Werkstatt-PC' }), 'acme/shop');

  await expect.element(text('Liegt auf Werkstatt-PC.')).toBeVisible();
});

test('a_failed_reload_of_a_project_is_said', async () => {
  const company = sampleCompany();
  const host = start(company);
  await show();
  await pick(/acme\/shop/);
  await calm();
  company.calls['projects.get'] = () => {
    throw new CallProblem('failed');
  };

  const project = company.sections.projects.find(({ name }) => name === 'acme/shop')!;
  host.push({
    name: 'projects',
    items: [{ ...project, lastChange: new Date().toISOString() }],
    removed: [],
  });

  await expect.element(text('Nicht geladen.')).toBeVisible();
  await expect.element(page.getByRole('list', { name: 'Offene Aufträge' })).toBeVisible();
});

function withPause(pause: () => unknown): Company {
  const company = sampleCompany();
  company.calls['projects.pause'] = pause as never;
  return company;
}

test('pausing_pauses', async () => {
  const pause = vi.fn((_: unknown) => ({}));
  const company = withPause(pause as never);
  await openProject(company, 'acme/shop');
  await button('Pausieren').click();

  const { id } = company.sections.projects.find(({ name }) => name === 'acme/shop')!;
  await expect.poll(() => pause.mock.calls).toEqual([[{ projectId: id, paused: true }]]);
});

test('a_failed_pause_is_said', async () => {
  const company = withPause(() => {
    throw new CallProblem('refused', 'Das geht gerade nicht.');
  });
  await openProject(company, 'acme/shop');
  await button('Pausieren').click();

  await expect.element(page.getByRole('alert')).toMatchTextContent('Das geht gerade nicht.');
});

test('a_double_click_does_not_undo_the_pause', async () => {
  const pause = vi.fn(() => ({}));
  const company = sampleCompany();
  company.calls['projects.pause'] = pause;
  const host = start(company);
  await show();
  await pick(/acme\/shop/);
  await calm();
  const project = company.sections.projects.find(({ name }) => name === 'acme/shop')!;
  pause.mockImplementation(() => {
    host.push({ name: 'projects', items: [{ ...project, paused: true }], removed: [] });
    return {};
  });

  setGuard(60_000);
  await userEvent.dblClick(button('Pausieren'));

  await expect.element(button('Fortsetzen')).toBeVisible();
  expect(pause).toHaveBeenCalledOnce();
});

test('delivery_without_a_workflow_is_saved_as_off', async () => {
  const company = withoutWorkflow();
  const save = vi.fn((_: unknown) => ({ problems: [], needsApply: false }));
  company.calls['projects.save'] = save as never;
  await openProject(company, 'acme/shop');
  await button('Speichern').click();

  await expect.element(text('Gespeichert.')).toBeVisible();
  expect(save.mock.lastCall![0]).toMatchObject({
    delivery: { workflow: null, afterEveryChange: false },
  });
});

test('a_field_changed_during_saving_is_not_called_saved', async () => {
  const company = sampleCompany();
  const answer = held<{ problems: []; needsApply: boolean }>();
  company.calls['projects.save'] = (() => answer.promise) as never;
  await openProject(company, 'acme/shop');
  await button('Speichern').click();
  await page.getByRole('textbox', { name: 'Umgebung' }).fill('Produktion');
  answer.give({ problems: [], needsApply: false });

  await expect.element(button('Speichern')).not.toHaveAttribute('aria-busy');
  await expect.element(text('Gespeichert.')).not.toBeInTheDocument();
});

test('a_blocked_preview_window_is_said_and_can_be_opened', async () => {
  const opened = vi.spyOn(window, 'open').mockReturnValue(null);
  await openProject(sampleCompany(), 'acme/shop');
  await button('Ansehen').click();

  await expect
    .element(page.getByRole('alert'))
    .toMatchTextContent('Der Browser hat das neue Fenster blockiert.');
  opened.mockReturnValue({} as Window);
  await button('Jetzt öffnen').click();

  expect(opened).toHaveBeenCalledTimes(2);
  await expect.element(page.getByRole('alert')).not.toBeInTheDocument();
  opened.mockRestore();
});

test('a_failed_pause_says_what_did_not_happen', async () => {
  const company = sampleCompany();
  company.calls['projects.pause'] = () => {
    throw new CallProblem('failed');
  };
  await openProject(company, 'acme/shop');
  await button('Pausieren').click();

  await expect
    .element(page.getByRole('alert'))
    .toHaveTextContent('Nicht angehalten. Versuch es noch einmal.');
});

test('the_opened_preview_cannot_reach_back', async () => {
  const opened = { opener: window as Window | null };
  const open = vi.spyOn(window, 'open').mockReturnValue(opened as Window);
  await openProject(sampleCompany(), 'acme/shop');
  await button('Ansehen').click();

  await expect.poll(() => open.mock.calls).toHaveLength(1);
  await expect.poll(() => opened.opener).toBeNull();
  open.mockRestore();
});
