import type { OfficePerson } from '../../src/office/state';

export const person = (id: string, over: Partial<OfficePerson> = {}): OfficePerson => ({
  id,
  name: id,
  role: id,
  title: id,
  team: 'Entwicklung',
  activity: 'writing',
  doing: '',
  since: 0,
  hand: false,
  partner: null,
  look: {
    hair: 'short',
    hairTone: 0.2,
    skin: 0.7,
    cloth: 0.4,
    width: 1,
    top: 'shirt',
    extra: 'none',
  },
  ...over,
});
