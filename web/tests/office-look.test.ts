import { describe, expect, it } from 'vitest';
import { lookRanges, standardLook } from '../src/office/figure/look';
import { ceoId, type FigureLook } from '../src/office/state';

const expected: Record<string, FigureLook> = {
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

function look(
  hair: FigureLook['hair'],
  hairTone: number,
  skin: number,
  cloth: number,
  width: number,
  extra: FigureLook['extra'],
  top: FigureLook['top'],
): FigureLook {
  return { hair, hairTone, skin, cloth, width, top, extra };
}

const others = Array.from({ length: 40 }, (_, index) => `person-${index}`);

describe('look', () => {
  it('template_people_have_their_look', () => {
    for (const [role, wanted] of Object.entries(expected)) {
      expect(standardLook('any-id', role), role).toEqual(wanted);
      expect(standardLook('other-id', role), role).toEqual(wanted);
    }
  });

  it('unknown_person_always_gets_the_same_look', () => {
    const looks = others.map((id) => standardLook(id, 'intern'));
    expect(others.map((id) => standardLook(id, 'intern'))).toEqual(looks);
    expect(new Set(looks.map((one) => JSON.stringify(one))).size).toBeGreaterThan(30);
    for (const one of looks) {
      for (const [name, { from, to }] of Object.entries(lookRanges)) {
        const value = one[name as keyof typeof lookRanges];
        expect(value, name).toBeGreaterThanOrEqual(from);
        expect(value, name).toBeLessThanOrEqual(to);
      }
    }
  });

  it('every_kind_appears_among_many_people', () => {
    const looks = Array.from({ length: 200 }, (_, index) =>
      standardLook(`person-${index}`, 'intern'),
    );
    const kinds = {
      hair: ['short', 'long', 'curly', 'bun', 'pony', 'cap', 'scarf', 'bald'],
      top: ['shirt', 'tee', 'hoodie', 'sweater', 'blazer'],
      extra: ['none', 'glasses', 'beard', 'phones'],
    } as const;
    for (const [part, names] of Object.entries(kinds))
      for (const name of names) {
        const count = looks.filter((one) => one[part as keyof typeof kinds] === name).length;
        expect(count, name).toBeGreaterThanOrEqual(looks.length / names.length / 2);
      }
  });

  it('neighbouring_ids_do_not_dress_alike', () => {
    const looks = Array.from({ length: 200 }, (_, index) => standardLook(`dev-${index}`, 'intern'));
    const alike = looks
      .slice(1)
      .filter((one, index) => one.top === looks[index]!.top && one.extra === looks[index]!.extra);
    expect(alike.length / looks.length).toBeLessThan(0.12);
  });

  it('no_beard_with_a_scarf_and_no_phones_on_a_cap', () => {
    for (let index = 0; index < 2000; index += 1) {
      const { hair, extra } = standardLook(`person-${index}`, 'intern');
      expect(hair === 'scarf' && extra === 'beard').toBe(false);
      expect(hair === 'cap' && extra === 'phones').toBe(false);
    }
  });
});
