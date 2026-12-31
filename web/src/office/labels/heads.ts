import type { Figure } from '../sim/shapes';
import { inSight, overHead, type Project } from './anchors';
import type { Head } from './boxes';

// below the point the name stands on
const head = { from: 0.05, to: 0.35 };

export function headBoxes(
  figures: readonly Pick<Figure, 'id' | 'x' | 'z' | 'seated'>[],
  project: Project,
): Head[] {
  return figures.flatMap((figure) => {
    const point = overHead(figure);
    const top = project({ ...point, y: point.y - head.from });
    const bottom = project({ ...point, y: point.y - head.to });
    if (!inSight(top) || !inSight(bottom)) return [];
    const half = Math.abs(bottom.y - top.y) / 2;
    return {
      owner: figure.id,
      left: top.x - half,
      top: top.y,
      right: top.x + half,
      bottom: bottom.y,
    };
  });
}
