import type { Company, Figure } from '../../src/office/sim/shapes';
import type { Frame } from '../../src/office/views/view';
import { companyOf } from './officeCamera';

export const companyWith = (...figures: Figure[]): Company => ({
  ...companyOf(...figures),
  chairs: [],
  active: new Set(),
  counts: () => ({ working: 0, waiting: 0, archive: 0, pause: 0 }),
});

export const frameOf = (company: Company, over: Partial<Frame> = {}): Frame => ({
  company,
  lens: { x: 17, y: 0, z: 16, distance: 40, azimuth: 0, polar: 1, spread: 0.23 },
  time: 0,
  seconds: 1 / 60,
  motion: true,
  width: 640,
  height: 360,
  ratio: 1,
  zoom: 40,
  pointer: null,
  room: null,
  hovered: null,
  ...over,
});
