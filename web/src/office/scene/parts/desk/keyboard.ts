import { BoxGeometry } from 'three';
import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';

// keys of one width in a row, as [width, how many]
function layout(row: number): readonly (readonly [number, number])[] {
  if (row === 0)
    return [
      [0.033, 2],
      [0.024, 1],
      [0.12, 1],
      [0.024, 2],
    ];
  return [
    [0.021 + row * 0.003, 1],
    [0.021, 10],
    [0.028, 1],
  ];
}

function keyRow(kit: Kit, random: Random, row: number): void {
  let used = -0.188;
  for (const [width, count] of layout(row))
    for (let index = 0; index < count && used + width <= 0.19; index += 1) {
      const key = new BoxGeometry(width - 0.004, 0.008, 0.019);
      key.translate(-(used + width / 2), 0.018, -0.05 + row * 0.0245);
      kit.add(key, between(random, 0.5, 0.66));
      used += width;
    }
}

export function keyboard(kit: Kit, random: Random): void {
  kit.small(0, 0, 0, 0.4, 0.014, 0.135, 0.16, { edge: 0.5 });
  for (let row = 0; row < 5; row += 1) keyRow(kit, random, row);
}
