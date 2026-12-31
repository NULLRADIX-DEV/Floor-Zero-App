import { CallProblem } from '../api/call';

export const notLoaded = 'Nicht geladen.';

const again = (what: string) => `Nicht ${what}. Versuch es noch einmal.`;

export const failures = {
  save: again('gespeichert'),
  approve: again('freigegeben'),
  giveBack: again('zurückgegeben'),
  answer: again('beantwortet'),
  grant: again('erlaubt'),
  refuse: again('abgelehnt'),
  remove: again('entfernt'),
  erase: again('gelöscht'),
  cancel: again('abgebrochen'),
  send: again('gesendet'),
  deliver: again('ausgeliefert'),
  stop: again('angehalten'),
  resume: again('fortgesetzt'),
  upload: again('hochgeladen'),
  apply: again('angepasst'),
};

// what the host said itself: it refused, never answered or does not know this window
const told = new Set(['refused', 'offline', 'closed']);

export const failed = (sentence: string) => (error: unknown) =>
  error instanceof CallProblem && told.has(error.code) ? error.message : sentence;
