export type Activity =
  | 'writing'
  | 'searching'
  | 'running'
  | 'talking'
  | 'thinking'
  | 'planning'
  | 'reviewing'
  | 'waiting'
  | 'free';
export type Hair = 'short' | 'long' | 'curly' | 'bun' | 'pony' | 'cap' | 'scarf' | 'bald';
export type Top = 'shirt' | 'tee' | 'hoodie' | 'sweater' | 'blazer';
export type Extra = 'none' | 'glasses' | 'beard' | 'phones';

export interface FigureLook {
  hair: Hair;
  hairTone: number;
  skin: number;
  cloth: number;
  width: number;
  top: Top;
  extra: Extra;
}

export interface OfficePerson {
  id: string;
  name: string;
  role: string;
  title: string;
  team: string;
  activity: Activity;
  doing: string;
  since: number; // epoch milliseconds
  hand: boolean; // waits for the CEO
  partner: string | null; // whose work is reviewed, whom it talks to
  look: FigureLook;
}

export interface OfficePlan {
  title: string;
  steps: number;
  done: number;
}

export interface OfficeState {
  people: readonly OfficePerson[];
  ceo: FigureLook;
  plan: OfficePlan | null;
  doneToday: number;
  needsYou: number;
}

export type OfficeMoment =
  { kind: 'message'; from: string; to: string } | { kind: 'result'; person: string; good: boolean };

export const ceoId = 'ceo';
