import { bones } from '../../figure/skeleton';
import { randomOf } from '../../random';
import type { Packed } from '../../scene/packed';
import { Cloud, surfaceOf, type Spread } from './cloud';

const head = bones.findIndex((bone) => bone.name === 'head');

const skin: Spread = {
  finest: 0.0078,
  widest: 0.045,
  pixelsApart: 3.5,
  size: 1.2,
  // dark hair, mid cloth and light skin stay apart
  brightness: (tone) => 0.14 + 1.1 * Math.pow(tone, 1.4),
  lamp: true,
  underside: true,
  tag: (bone) => bone,
  // faces need more to be read
  closer: (bone) => (bone === head ? 1.3 : 1),
};

// every point says which bone it follows
export function bodyDots(body: Packed, seedKey: string): Packed {
  const cloud = new Cloud();
  cloud.surface(surfaceOf(body), skin, randomOf(`dots:person:${seedKey}`));
  return cloud.pack();
}
