import type { Random } from '../../../random';
import type { Kit } from '../../kit';
import { drives } from './drives';
import { grille } from './grille';
import { patchPanel } from './patchPanel';

// one slot of the cabinet, what sits in it is up to chance
export function unit(kit: Kit, random: Random, y: number): void {
  const kind = random();
  kit.small(0, y, 0.403, 0.5, 0.084, 0.02, kind > 0.85 ? 0.05 : 0.13, { edge: 0.3 });
  if (kind < 0.55) drives(kit, y);
  else if (kind < 0.85) patchPanel(kit, random, y);
  else grille(kit, y);
}
