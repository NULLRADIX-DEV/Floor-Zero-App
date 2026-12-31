import type { Random } from '../../random';
import type { OfficePlan } from '../../state';
import { paintRect, shade, trace, type Brush } from './brush';

const mostTicks = 5;
const mostNotes = 15;
const titleRoom = 850;
const longestTitle = 100;

// the board is split into ticks on the left, the curve and the notes on the right
const tickArea = { top: 160, height: 390 };
const noteArea = { left: 960, top: 62, width: 448, height: 512 };
const noteSize = 92;
const fullColumns = 4;

export function drawPlanBoard(
  brush: Brush,
  width: number,
  height: number,
  plan: OfficePlan | null,
  random: Random,
): void {
  paintRect(brush, shade(201, 3), 0, 0, width, height);
  if (!plan) return;
  brush.save();
  brush.strokeStyle = shade(58, 4);
  brush.lineCap = 'round';
  drawTitle(brush, plan.title);
  drawTicks(brush, plan);
  drawCurve(brush);
  drawNotes(brush, plan, random);
  brush.restore();
}

function drawTitle(brush: Brush, title: string): void {
  brush.fillStyle = shade(43, 3);
  brush.font = '600 46px "Space Grotesk Variable"';
  brush.fillText(fitted(brush, title), 50, 78);
}

// whole letters only, and never more of them than could fit
function fitted(brush: Brush, title: string): string {
  const letters = [...title];
  if (letters.length <= longestTitle && brush.measureText(title).width <= titleRoom) return title;
  let length = Math.min(letters.length, longestTitle);
  const cut = () => `${letters.slice(0, length).join('').trimEnd()}...`;
  while (length > 0 && brush.measureText(cut()).width > titleRoom) length -= 1;
  return cut();
}

// at most five lines, the window follows the present step
function drawTicks(brush: Brush, { steps, done }: OfficePlan): void {
  const count = Math.min(steps, mostTicks);
  const first = Math.max(0, Math.min(done - 2, steps - count));
  const pitch = tickArea.height / Math.max(count, 3);
  brush.lineWidth = 4;
  for (let index = 0; index < count; index += 1)
    drawTickLine(brush, index, tickArea.top + pitch * (index + 0.5), first + index < done);
}

function drawTickLine(brush: Brush, index: number, middle: number, ticked: boolean): void {
  brush.strokeRect(62, middle - 20, 40, 40);
  if (ticked) {
    trace(brush, [69, middle], [80, middle + 13], [112, middle - 27]);
    brush.stroke();
  }
  trace(brush, [135, middle]);
  for (let x = 135; x < 345 + ((index * 53) % 90) * 1.6;) {
    x += 18;
    brush.lineTo(x, middle + Math.sin(x * 0.87 + index) * 8);
  }
  brush.stroke();
}

function drawCurve(brush: Brush): void {
  brush.lineWidth = 4;
  trace(brush, [560, 180], [560, 540], [880, 540]);
  brush.stroke();
  brush.lineWidth = 7;
  brush.beginPath();
  brush.moveTo(568, 518);
  brush.bezierCurveTo(680, 495, 720, 300, 870, 215);
  brush.stroke();
}

// fewer steps give larger notes
function drawNotes(brush: Brush, { steps, done }: OfficePlan, random: Random): void {
  const count = Math.min(steps, mostNotes);
  const columns = Math.max(2, Math.ceil(Math.sqrt(count)));
  for (let index = 0; index < count; index += 1) {
    brush.save();
    brush.translate(
      noteArea.left + (index % columns) * (noteArea.width / columns),
      noteArea.top + Math.floor(index / columns) * (noteArea.height / columns),
    );
    brush.scale(fullColumns / columns, fullColumns / columns);
    drawNote(brush, index, index < done, random);
    brush.restore();
  }
}

function drawNote(brush: Brush, index: number, done: boolean, random: Random): void {
  const odd = index % 2 === 1;
  const paper = done ? (odd ? shade(93, 5) : shade(143, 6)) : odd ? shade(226, 3) : shade(246, 1);
  brush.rotate((random() - 0.5) * 0.16);
  brush.globalAlpha = 0.18;
  paintRect(brush, shade(0, 0), 5, 7, noteSize, noteSize);
  brush.globalAlpha = 1;
  paintRect(brush, paper, 0, 0, noteSize, noteSize);
  brush.strokeStyle = shade(done ? 17 : 68, 0);
  brush.lineWidth = 3;
  for (let line = 0; line < 4; line += 1) scribble(brush, 24 + line * 17, random);
}

function scribble(brush: Brush, y: number, random: Random): void {
  brush.beginPath();
  brush.moveTo(12, y);
  const end = 40 + random() * 42;
  for (let x = 12; x < end;) {
    x += 7;
    brush.lineTo(x, y + (random() - 0.5) * 6);
  }
  brush.stroke();
}
