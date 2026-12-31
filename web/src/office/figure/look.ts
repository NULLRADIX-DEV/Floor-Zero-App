import { between, randomOf, type Random } from '../random';
import { ceoId, type Extra, type FigureLook, type Hair, type Top } from '../state';

const hairs: readonly Hair[] = ['short', 'long', 'curly', 'bun', 'pony', 'cap', 'scarf', 'bald'];
const tops: readonly Top[] = ['shirt', 'tee', 'hoodie', 'sweater', 'blazer'];
const extras: readonly Extra[] = ['none', 'glasses', 'beard', 'phones'];

export const lookRanges = Object.freeze({
  hairTone: { from: 0.08, to: 0.92 },
  skin: { from: 0.45, to: 0.88 },
  cloth: { from: 0.12, to: 0.88 },
  width: { from: 0.92, to: 1.12 },
});

const look = (
  hair: Hair,
  hairTone: number,
  skin: number,
  cloth: number,
  width: number,
  extra: Extra,
  top: Top,
): FigureLook => ({ hair, hairTone, skin, cloth, width, top, extra });

const template: Readonly<Record<string, FigureLook>> = {
  cto: look('bun', 0.9, 0.8, 0.16, 1, 'glasses', 'blazer'),
  'dev-manager': look('short', 0.7, 0.78, 0.75, 1.04, 'none', 'shirt'),
  allrounder: look('curly', 0.15, 0.52, 0.82, 1.02, 'phones', 'hoodie'),
  backend: look('short', 0.88, 0.82, 0.22, 1.04, 'none', 'hoodie'),
  devops: look('cap', 0.14, 0.76, 0.55, 1.1, 'beard', 'tee'),
  frontend: look('long', 0.82, 0.8, 0.85, 0.94, 'none', 'tee'),
  tester: look('curly', 0.85, 0.82, 0.35, 1.03, 'none', 'shirt'),
  'logic-reviewer': look('long', 0.14, 0.78, 0.78, 0.95, 'glasses', 'blazer'),
  [ceoId]: look('short', 0.2, 0.78, 0.62, 1.02, 'none', 'hoodie'),
};

const any = <T>(random: Random, values: readonly T[]): T =>
  values[Math.floor(random() * values.length)]!;

const within = (random: Random, { from, to }: { from: number; to: number }): number =>
  Math.round(between(random, from, to) * 100) / 100;

// a beard melts into a headscarf, the band of the phones ends in a cap
const clashes: Partial<Record<Hair, Extra>> = { scarf: 'beard', cap: 'phones' };

function seededLook(id: string): FigureLook {
  // the id comes first, so that counted ids do not dress alike
  const random = randomOf(`${id}:look`);
  const hair = any(random, hairs);
  return look(
    hair,
    within(random, lookRanges.hairTone),
    within(random, lookRanges.skin),
    within(random, lookRanges.cloth),
    within(random, lookRanges.width),
    any(
      random,
      extras.filter((extra) => extra !== clashes[hair]),
    ),
    any(random, tops),
  );
}

export function standardLook(id: string, role: string): FigureLook {
  const known = Object.hasOwn(template, role) ? template[role] : undefined;
  return known ? { ...known } : seededLook(id);
}
