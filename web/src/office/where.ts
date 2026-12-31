import type { Edges } from './office';

interface Corner {
  x: number;
  y: number;
  z: number;
}

type Project = (point: Corner) => { x: number; y: number; depth: number };

interface Screen {
  left: number;
  top: number;
  width: number;
  height: number;
}

// the rect of a box in page coordinates, null when its middle is not in the free part
export function pageRect(
  { min, max }: { min: Corner; max: Corner },
  project: Project,
  screen: Screen,
  edges: Edges,
) {
  const seen = [min.x, max.x].flatMap((x) =>
    [min.y, max.y].flatMap((y) => [min.z, max.z].map((z) => project({ x, y, z }))),
  );
  if (seen.some(({ depth }) => depth >= 1)) return null;

  const across = seen.map(({ x }) => x);
  const down = seen.map(({ y }) => y);
  const [left, right] = [Math.min(...across), Math.max(...across)];
  const [top, bottom] = [Math.min(...down), Math.max(...down)];
  const x = (left + right) / 2;
  const y = (top + bottom) / 2;
  const free =
    x >= edges.left &&
    x <= screen.width - edges.right &&
    y >= edges.top &&
    y <= screen.height - edges.bottom;
  if (!free) return null;
  return { x: screen.left + left, y: screen.top + top, width: right - left, height: bottom - top };
}
