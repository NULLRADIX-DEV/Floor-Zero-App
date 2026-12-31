import type { Activity, OfficeMoment, OfficePerson, OfficeState } from '../src/office/state';
import { crowd } from './crowd';

// invented days: now and then somebody does something else
const activities: readonly Activity[] = [
  'writing',
  'writing',
  'writing',
  'running',
  'thinking',
  'searching',
  'planning',
  'reviewing',
  'talking',
  'waiting',
  'free',
  'free',
];

const doing: Record<Activity, string> = {
  writing: 'Works on acme/shop',
  searching: 'Searches the archive',
  running: 'Runs the tests',
  talking: 'Talks it over',
  thinking: 'Thinks about acme/docs',
  planning: 'Plans acme/shop',
  reviewing: 'Reviews acme/shop',
  waiting: 'Waits for an answer',
  free: '',
};

const words = ['Done, have a look at example.org.', 'The tests are green.', 'One question left.'];

const one = <T>(list: readonly T[]): T => list[Math.floor(Math.random() * list.length)]!;

// a long search or thought counts from before, so it shows at once
const since = () => Date.now() - (Math.random() < 0.5 ? 90_000 : 0);

export class Life {
  state: OfficeState = {
    ...crowd,
    people: crowd.people.map((person) => ({
      ...person,
      doing: doing[person.activity],
      since: Date.now(),
    })),
  };

  change(): void {
    const person = one(this.state.people);
    const activity = one(activities);
    const partner = one(this.state.people.filter((other) => other !== person)).id;
    this.put({
      ...person,
      activity,
      doing: doing[activity],
      since: since(),
      hand: activity === 'waiting' && Math.random() < 0.5,
      partner: activity === 'talking' || activity === 'reviewing' ? partner : null,
    });
  }

  moment(): OfficeMoment {
    const [from, to] = [one(this.state.people).id, one(this.state.people).id];
    if (Math.random() < 0.75) return { kind: 'message', from, to };
    const good = Math.random() < 0.7;
    if (good) this.state = { ...this.state, doneToday: this.state.doneToday + 1 };
    return { kind: 'result', person: from, good };
  }

  speech(): [string, string] {
    return [one(this.state.people).id, one(words)];
  }

  private put(person: OfficePerson): void {
    const people = this.state.people.map((other) => (other.id === person.id ? person : other));
    const needsYou = people.filter((other) => other.hand).length;
    this.state = { ...this.state, people, needsYou };
  }
}
