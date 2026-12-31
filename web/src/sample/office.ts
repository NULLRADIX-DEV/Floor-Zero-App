import type { MomentKind, PersonView } from '../api/types.gen';
import type { Sections, Flows } from './answers';

const pause = 4000;

const idOf = (people: PersonView[], role: string) =>
  people.find((person) => person.role === role)!.id;

const partnered = (people: PersonView[], role: string, partner: string) => ({
  id: idOf(people, role),
  partnerId: idOf(people, partner),
  look: null,
});

export const officeSections = (people: PersonView[]): Pick<Sections, 'figures' | 'office'> => ({
  figures: [partnered(people, 'logic-reviewer', 'backend'), partnered(people, 'tester', 'backend')],
  office: [{ id: 'office', style: 'solid', messages: true, volume: 0.5 }],
});

// Kind, person and receiver by role
const script: [MomentKind, string, string?][] = [
  ['message', 'cto', 'dev-manager'],
  ['message', 'dev-manager', 'allrounder'],
  ['message', 'allrounder', 'backend'],
  ['message', 'backend', 'logic-reviewer'],
  ['message', 'logic-reviewer', 'backend'],
  ['passed', 'backend'],
  ['message', 'frontend', 'cto'],
  ['message', 'devops', 'dev-manager'],
  ['message', 'tester', 'allrounder'],
  ['failed', 'allrounder'],
];

export const officeMoments = (people: PersonView[], clock: string): Flows['moments'] =>
  script.map(([kind, from, to], index) => ({
    id: index + 1,
    at: new Date(Date.parse(clock) + index * pause).toISOString(),
    kind,
    personId: idOf(people, from),
    toPersonId: to ? idOf(people, to) : null,
  }));
