import type { FieldProblem, SettingsView } from '../../api/types.gen';
import { readNumber } from '../../parts/readNumber';

const refused = (field: string, text: string): FieldProblem[] => [{ field, entry: null, text }];

export const person = {
  start: { name: '', mail: '' },
  from: ({ person }: SettingsView) => ({ ...person }),
  check: (form: { name: string; mail: string }) => ({ person: { ...form } }),
};

const noProjects = {
  folders: [] as string[],
  owners: [] as string[],
  released: [] as string[],
  blocked: [] as string[],
  words: [] as string[],
  confirmed: false,
};

export type ProjectsForm = typeof noProjects;

export const projects = {
  start: noProjects,
  from: ({ projects }: SettingsView): ProjectsForm => ({
    folders: [...projects.folders],
    owners: [...projects.owners],
    released: [...projects.released],
    blocked: [...projects.blocked],
    words: [...(projects.blockedWords ?? [])],
    confirmed: projects.blockedWords !== null,
  }),
  check: ({ words, confirmed, ...lists }: ProjectsForm) => ({
    projects: { ...lists, blockedWords: confirmed ? words : null },
  }),
};

export const company = {
  start: { budget: '' },
  from: ({ company }: SettingsView) => ({
    budget: company ? String(company.topicBudgetUsd).replace('.', ',') : '',
  }),
  check: ({ budget }: { budget: string }) => {
    const topicBudgetUsd = readNumber(budget, 2);
    return topicBudgetUsd
      ? { company: { topicBudgetUsd } }
      : refused(
          'company.topicBudgetUsd',
          'Bitte einen Betrag über 0 ohne Tausenderpunkt eingeben, zum Beispiel 50 oder 7,50.',
        );
  },
};

export const device = {
  start: { name: '', houseRules: '' },
  from: ({ device }: SettingsView) => ({
    name: device.name,
    houseRules: device.houseRules ?? '',
  }),
  // the warning mark belongs to the account, the stored one goes back unchanged
  check: ({ name, houseRules }: { name: string; houseRules: string }, warnAt: number) => ({
    device: { name, houseRules: houseRules.trim() || null, warnAt },
  }),
};
