import type { Counts } from '../../sim/shapes';
import { paintRect, shade, type Brush } from './brush';

export type BoardNumbers = Counts & { doneToday: number; needsYou: number };

const labels: readonly (readonly [keyof BoardNumbers, string])[] = [
  ['working', 'Arbeiten'],
  ['waiting', 'Warten'],
  ['archive', 'Archiv'],
  ['pause', 'Pause'],
  ['doneToday', 'Fertig heute'],
  ['needsYou', 'Braucht dich'],
];
const columns = 3;
const numberRoom = 116;

export function drawNumberBoard(
  brush: Brush,
  width: number,
  height: number,
  numbers: BoardNumbers,
): void {
  brush.save();
  paintRect(brush, shade(12, 1), 0, 0, width, height);
  for (const [index, [key, label]] of labels.entries()) {
    const x = 34 + (index % columns) * 330;
    const y = 24 + Math.floor(index / columns) * 134;
    drawNumber(brush, numbers[key], x, y + 82);
    brush.fillStyle = shade(132, 7);
    brush.font = '500 27px "Inter Variable"';
    brush.fillText(label, x + 128, y + 78);
    if (index % columns) paintRect(brush, shade(36, 4), x - 22, y + 12, 2, 84);
  }
  paintRect(brush, shade(36, 4), 34, 148, 956, 2);
  brush.restore();
}

// every digit has its own place, so a change moves nothing else
function drawNumber(brush: Brush, value: number, left: number, baseline: number): void {
  brush.fillStyle = shade(250, 1);
  brush.font = '640 92px "Roboto Flex Variable"';
  const digits = [...String(value)];
  const place = Math.min(brush.measureText('0').width, numberRoom / digits.length);
  brush.textAlign = 'center';
  for (const [index, digit] of digits.entries())
    brush.fillText(digit, left + place * (index + 0.5), baseline, place);
  brush.textAlign = 'start';
}
