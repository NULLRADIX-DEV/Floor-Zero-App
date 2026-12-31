import type { PoseId } from '../src/office/figure/poseId';
import type { BoardNumbers } from '../src/office/scene/surfaces/numberBoard';
import { pieces } from '../src/office/floor/pieces';
import type {
  Activity,
  Extra,
  FigureLook,
  Hair,
  OfficePerson,
  OfficeState,
  Top,
} from '../src/office/state';
import { ceoId } from '../src/office/state';

// desk, hair, hair tone, skin, cloth, width, extra, top
type Row = readonly [string, Hair, number, number, number, number, Extra, Top];

// the order gives every person the number of its desk in the reference
const rows: readonly Row[] = [
  ['cto', 'bun', 0.9, 0.8, 0.16, 1, 'glasses', 'blazer'],
  ['lead-2', 'short', 0.12, 0.6, 0.3, 1.08, 'beard', 'shirt'],
  ['lead-3', 'curly', 0.8, 0.74, 0.5, 0.95, 'none', 'sweater'],
  ['lead-4', 'bald', 0.5, 0.82, 0.2, 1.1, 'beard', 'blazer'],
  ['archive-1', 'long', 0.88, 0.82, 0.38, 0.95, 'glasses', 'sweater'],
  ['dev-manager', 'short', 0.7, 0.78, 0.75, 1.04, 'none', 'shirt'],
  ['quality-1', 'pony', 0.14, 0.68, 0.8, 0.95, 'none', 'shirt'],
  ['media-1', 'cap', 0.85, 0.62, 0.28, 1.06, 'beard', 'hoodie'],
  ['business-1', 'long', 0.16, 0.84, 0.55, 0.96, 'none', 'blazer'],
  ['allrounder', 'curly', 0.15, 0.52, 0.82, 1.02, 'phones', 'hoodie'],
  ['dev-2', 'bun', 0.15, 0.78, 0.4, 0.95, 'glasses', 'sweater'],
  ['backend', 'short', 0.88, 0.82, 0.22, 1.04, 'none', 'hoodie'],
  ['dev-4', 'scarf', 0.74, 0.7, 0.45, 0.98, 'none', 'sweater'],
  ['devops', 'cap', 0.14, 0.76, 0.55, 1.1, 'beard', 'tee'],
  ['frontend', 'long', 0.82, 0.8, 0.85, 0.94, 'none', 'tee'],
  ['dev-7', 'short', 0.16, 0.82, 0.7, 0.98, 'glasses', 'sweater'],
  ['dev-8', 'pony', 0.1, 0.52, 0.5, 0.94, 'none', 'hoodie'],
  ['dev-9', 'bald', 0.4, 0.78, 0.25, 1.1, 'glasses', 'tee'],
  ['dev-10', 'short', 0.1, 0.8, 0.48, 0.98, 'phones', 'hoodie'],
  ['tester', 'curly', 0.85, 0.82, 0.35, 1.03, 'none', 'shirt'],
  ['logic-reviewer', 'long', 0.14, 0.78, 0.78, 0.95, 'glasses', 'blazer'],
  ['quality-4', 'short', 0.13, 0.68, 0.2, 1.05, 'beard', 'hoodie'],
  ['quality-5', 'bun', 0.72, 0.83, 0.55, 0.95, 'none', 'tee'],
  ['media-2', 'cap', 0.88, 0.55, 0.85, 1, 'none', 'tee'],
  ['media-3', 'long', 0.1, 0.81, 0.28, 0.94, 'phones', 'hoodie'],
  ['media-4', 'short', 0.13, 0.62, 0.52, 1.04, 'beard', 'shirt'],
  ['media-5', 'pony', 0.84, 0.82, 0.8, 0.95, 'phones', 'sweater'],
  ['business-2', 'bald', 0.75, 0.81, 0.5, 1.05, 'glasses', 'sweater'],
  ['business-3', 'curly', 0.82, 0.8, 0.85, 0.95, 'none', 'shirt'],
  ['business-4', 'short', 0.88, 0.82, 0.14, 1.06, 'glasses', 'blazer'],
];

const template: Readonly<Record<string, string>> = {
  cto: 'Helena Voss',
  'dev-manager': 'Ruben Thaler',
  allrounder: 'Kai Nowak',
  backend: 'Jonas Weidt',
  devops: 'Timo Krug',
  frontend: 'Nadja Roth',
  tester: 'Paul Ebner',
  'logic-reviewer': 'Mira Stein',
};

export const ceoLook: FigureLook = {
  hair: 'short',
  hairTone: 0.2,
  skin: 0.78,
  cloth: 0.62,
  width: 1.02,
  top: 'hoodie',
  extra: 'none',
};

// a number is the desk number of the reference
export const deskOf = (role: string): number | null => {
  const desk = role === ceoId ? rows.length : rows.findIndex(([id]) => id === role);
  return desk < 0 ? null : desk;
};

export interface Standing {
  id: string; // the desk number, for the CEO 'ceo'
  desk: string;
  activity: Activity;
  pose: PoseId;
  seed: number;
  x: number;
  y: number;
  z: number;
  yaw: number;
  seated: number;
}

export const poseSecond = 10;

const seatBehindDesk = 0.63;

interface Elsewhere {
  activity: Activity;
  pose: PoseId;
  x: number;
  z: number;
  yaw: number;
  y?: number;
  seated?: number;
  seed?: number;
}

const paused = (pose: PoseId, x: number, z: number, yaw: number): Elsewhere => ({
  activity: 'free',
  pose,
  x,
  z,
  yaw,
});

// everybody who is not at the own desk, by desk number
const elsewhere: Readonly<Record<number, Elsewhere>> = {
  1: { activity: 'planning', pose: 'draw', x: 9.7, z: 1.1, yaw: Math.PI },
  10: { activity: 'planning', pose: 'rest', x: 10.5, z: 4.72, yaw: Math.PI, seated: 1 },
  4: { activity: 'searching', pose: 'search', x: 23.3, z: 1.1, yaw: Math.PI },
  13: { ...paused('sofa', 27, 28.95, Math.PI), y: -0.02, seated: 1 },
  17: { ...paused('pingPong', 18.05, 27.1, Math.PI / 2), seed: 0 },
  22: { ...paused('pingPong', 21.75, 27.1, -Math.PI / 2), seed: 1 },
  25: paused('box', 23.4, 24.75, Math.PI),
  26: paused('stretch', 25.9, 24.6, 0.3),
  28: paused('play', 32.5, 24.2, Math.PI / 2),
};

const thinking = new Set([12, 18, 27]);
const waiting = new Set([8, 29]);

function atDesk(number: number): Omit<Elsewhere, 'x' | 'z' | 'yaw'> {
  if (thinking.has(number)) return { activity: 'thinking', pose: 'think', seated: 1 };
  if (waiting.has(number)) return { activity: 'waiting', pose: 'rest', seated: 1 };
  return { activity: 'writing', pose: 'type', seated: 1 };
}

function seatOfDesk(id: string): { x: number; z: number; yaw: number } {
  const desk = pieces.find((piece) => piece.kind === 'desk' && piece.id === id)!;
  return {
    x: desk.x - Math.sin(desk.yaw) * seatBehindDesk,
    z: desk.z - Math.cos(desk.yaw) * seatBehindDesk,
    yaw: desk.yaw,
  };
}

function standing(desk: string, number: number): Standing {
  const place = elsewhere[number] ?? { ...atDesk(number), ...seatOfDesk(desk) };
  const { y = 0, seated = 0, seed = number * 1.37 } = place;
  return { ...place, id: String(number), desk, y, seated, seed };
}

export const ceoStanding: Standing = {
  id: ceoId,
  desk: ceoId,
  activity: 'free',
  pose: 'stand',
  seed: rows.length * 1.37,
  x: 6.1,
  y: 0,
  z: 7.9,
  yaw: 0.5,
  seated: 0,
};

// where the CEO stands in the walking shot
export const walkingCeo: Standing = { ...ceoStanding, x: 12.6, z: 10.7, yaw: 0.2 };

// one fixed list, the same in the bench and in the reference
export const standings: readonly Standing[] = rows.map(([desk], number) => standing(desk, number));

const counted = (...activities: Activity[]) =>
  standings.filter(({ activity }) => activities.includes(activity)).length;

export const boardNumbers: BoardNumbers = {
  working: counted('writing', 'thinking', 'planning'),
  waiting: counted('waiting'),
  archive: counted('searching'),
  pause: counted('free'),
  doneToday: 24,
  needsYou: 1,
};

const doing: Partial<Record<Activity, string>> = {
  writing: 'Works on acme/shop',
  thinking: 'Plans acme/docs',
  planning: 'Plans acme/shop',
  searching: 'Searches the archive',
};

// the eight of the template, then Person 9 to Person 30
const others = rows.filter(([desk]) => !template[desk]).map(([desk]) => desk);
const firstNumber = Object.keys(template).length + 1;
const nameOf = (desk: string) => template[desk] ?? `Person ${firstNumber + others.indexOf(desk)}`;

function person(
  [desk, hair, hairTone, skin, cloth, width, extra, top]: Row,
  number: number,
): OfficePerson {
  const { activity } = standings[number]!;
  return {
    id: String(number),
    name: nameOf(desk),
    role: desk,
    title: desk,
    team: '',
    activity,
    doing: doing[activity] ?? '',
    since: 0,
    hand: false,
    partner: null,
    look: { hair, hairTone, skin, cloth, width, top, extra },
  };
}

export const crowd: OfficeState = {
  people: rows.map(person),
  ceo: ceoLook,
  plan: { title: 'acme/shop', steps: 8, done: 3 },
  doneToday: boardNumbers.doneToday,
  needsYou: boardNumbers.needsYou,
};
