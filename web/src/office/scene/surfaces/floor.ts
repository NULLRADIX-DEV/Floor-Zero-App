import type { Area } from '../../floor/pieces';
import { floorSize, roomOf } from '../../floor/rooms';
import type { RoomId } from '../../floor/shapes';
import type { Random } from '../../random';
import { paintRect, shade, trace, type Brush } from './brush';

export const pixelsPerMetre = 80;

type Cover =
  | { floor: 'planks'; level: number }
  | { floor: 'carpet'; level: number }
  | { floor: 'tiles'; size: number; level: number; joint: Joint };

interface Joint {
  level: number;
  lift: number;
  alpha: number;
}

const paleJoint = (alpha: number): Joint => ({ level: 250, lift: 1, alpha });

const planks = (level: number): Cover => ({ floor: 'planks', level });
const carpet = (level: number): Cover => ({ floor: 'carpet', level });
const tiles = (size: number, level: number, joint: Joint): Cover => ({
  floor: 'tiles',
  size,
  level,
  joint,
});

// the order of the rooms is the order of chance
const covers: readonly (readonly [RoomId, Cover])[] = [
  ['ceo', planks(60)],
  ['plan', planks(54)],
  ['lead', carpet(43)],
  ['archive', planks(47)],
  ['server', tiles(0.6, 36, paleJoint(0.15))],
  ['dev', carpet(41)],
  ['quality', carpet(45)],
  ['media', carpet(36)],
  ['business', carpet(45)],
  ['freelance', tiles(1.2, 38, paleJoint(0.07))],
  ['pause', planks(57)],
];

const hallway = tiles(1, 44, paleJoint(0.1));
const barFloor = tiles(0.4, 60, { level: 12, lift: 1, alpha: 0.45 });
const bar: Area = { left: 11, back: 22.4, right: 20.6, front: 24.8 };

const pixels = (area: Area) =>
  [
    area.left * pixelsPerMetre,
    area.back * pixelsPerMetre,
    (area.right - area.left) * pixelsPerMetre,
    (area.front - area.back) * pixelsPerMetre,
  ] as const;

function layPlanks(brush: Brush, area: Area, level: number, random: Random): void {
  const [left, top, width, height] = pixels(area);
  brush.save();
  brush.beginPath();
  brush.rect(left, top, width, height);
  brush.clip();
  for (let z = top; z < top + height; z += 15)
    for (let x = left - random() * 150; x < left + width;) {
      const length = 110 + random() * 90;
      paintRect(brush, shade((level + (random() - 0.5) * 13) | 0), x, z, length - 1.2, 13.8);
      drawGrain(brush, x, z, length, random);
      x += length;
    }
  brush.restore();
}

function drawGrain(brush: Brush, x: number, z: number, length: number, random: Random): void {
  brush.globalAlpha = 0.16;
  brush.strokeStyle = shade(0, 0);
  brush.lineWidth = 0.8;
  for (let index = 0; index < 2; index += 1) {
    const y = z + 3 + random() * 8;
    brush.beginPath();
    brush.moveTo(x + 4, y);
    brush.bezierCurveTo(
      x + length * 0.3,
      y + 3 * (random() - 0.5),
      x + length * 0.6,
      y + 4 * (random() - 0.5),
      x + length - 6,
      y,
    );
    brush.stroke();
  }
  brush.globalAlpha = 1;
}

function layTiles(
  brush: Brush,
  area: Area,
  { size, level, joint }: Extract<Cover, { floor: 'tiles' }>,
  random: Random,
): void {
  const { left, back, right, front } = area;
  const unit = pixelsPerMetre;
  paintRect(brush, shade(level), ...pixels(area));
  for (let z = back; z < front; z += size)
    for (let x = left; x < right; x += size) {
      const style = shade((level + (random() - 0.5) * 7) | 0);
      const width = Math.min(size, right - x) * unit;
      paintRect(brush, style, x * unit, z * unit, width, Math.min(size, front - z) * unit);
    }
  brush.globalAlpha = joint.alpha;
  brush.strokeStyle = shade(joint.level, joint.lift);
  brush.lineWidth = 1.3;
  brush.beginPath();
  for (let x = left; x <= right + 0.01; x += size) {
    brush.moveTo(x * unit, back * unit);
    brush.lineTo(x * unit, front * unit);
  }
  for (let z = back; z <= front + 0.01; z += size) {
    brush.moveTo(left * unit, z * unit);
    brush.lineTo(right * unit, z * unit);
  }
  brush.stroke();
  brush.globalAlpha = 1;
}

function layCarpet(brush: Brush, area: Area, level: number, random: Random): void {
  const { left, back, right, front } = area;
  paintRect(brush, shade(level), ...pixels(area));
  brush.globalAlpha = 0.055;
  for (let index = 0; index < (right - left) * (front - back) * 420; index += 1) {
    const style = shade(random() > 0.5 ? 255 : 0, 0);
    const x = (left + random() * (right - left)) * pixelsPerMetre;
    paintRect(brush, style, x, (back + random() * (front - back)) * pixelsPerMetre, 1.6, 4);
  }
  brush.globalAlpha = 1;
}

function lay(brush: Brush, area: Area, cover: Cover, random: Random): void {
  if (cover.floor === 'planks') layPlanks(brush, area, cover.level, random);
  else if (cover.floor === 'carpet') layCarpet(brush, area, cover.level, random);
  else layTiles(brush, area, cover, random);
}

function drawVents(brush: Brush): void {
  brush.globalAlpha = 0.6;
  brush.fillStyle = shade(0, 0);
  for (let x = 28.8; x < 34; x += 0.6)
    for (let z = 2.7; z < 3.6; z += 0.6)
      for (let column = 0; column < 7; column += 1)
        for (let row = 0; row < 7; row += 1) {
          brush.beginPath();
          brush.arc(
            (x - 0.22 + column * 0.073) * pixelsPerMetre,
            (z - 0.22 + row * 0.073) * pixelsPerMetre,
            1.5,
            0,
            Math.PI * 2,
          );
          brush.fill();
        }
  brush.globalAlpha = 1;
}

function drawRug(
  brush: Brush,
  [x, z, width, depth]: readonly [number, number, number, number],
  cloth: string,
  seam: string,
): void {
  const unit = pixelsPerMetre;
  paintRect(brush, cloth, x * unit, z * unit, width * unit, depth * unit);
  brush.strokeStyle = seam;
  brush.lineWidth = 3;
  brush.strokeRect(
    (x + 0.12) * unit,
    (z + 0.12) * unit,
    (width - 0.24) * unit,
    (depth - 0.24) * unit,
  );
  brush.lineWidth = 1.2;
  brush.globalAlpha = 0.28;
  for (let index = 0; index < depth * 9 - 3; index += 1) {
    const y = (z + 0.2 + index / 9.6) * unit;
    trace(brush, [(x + 0.2) * unit, y], [(x + width - 0.2) * unit, y]);
    brush.stroke();
  }
  brush.globalAlpha = 1;
  for (let index = 0; index < width * 16; index += 1) {
    const fringe = x + index / 16;
    trace(
      brush,
      [fringe * unit, (z + depth) * unit],
      [(fringe + 0.01) * unit, (z + depth + 0.06) * unit],
    );
    brush.stroke();
  }
}

function drawOriginSign(brush: Brush): void {
  const unit = pixelsPerMetre;
  brush.save();
  brush.translate(3.6 * unit, 3.7 * unit);
  brush.strokeStyle = shade(250, 1);
  brush.globalAlpha = 0.7;
  brush.lineWidth = 2;
  brush.beginPath();
  brush.arc(0, 0, 1.55 * unit, 0, Math.PI * 2);
  brush.stroke();
  brush.globalAlpha = 0.35;
  brush.lineWidth = 1;
  brush.beginPath();
  brush.arc(0, 0, 1.7 * unit, 0, Math.PI * 2);
  brush.moveTo(-2.1 * unit, 0);
  brush.lineTo(2.1 * unit, 0);
  brush.moveTo(0, -2.1 * unit);
  brush.lineTo(0, 2.1 * unit);
  brush.stroke();
  brush.restore();
}

function drawLaneMarks(brush: Brush): void {
  const unit = pixelsPerMetre;
  brush.globalAlpha = 0.16;
  brush.fillStyle = shade(250, 1);
  for (let x = 0.5; x < floorSize.width; x += 1) brush.fillRect(x * unit - 1, 8 * unit - 6, 2, 12);
  for (let z = 9.5; z < 22; z += 1) brush.fillRect(16 * unit - 6, z * unit - 1, 12, 2);
  brush.globalAlpha = 1;
}

export function drawFloor(brush: Brush, width: number, height: number, random: Random): void {
  paintRect(brush, shade(42, 3), 0, 0, width, height);
  lay(brush, { left: 0, back: 0, right: floorSize.width, front: floorSize.depth }, hallway, random);
  for (const [room, cover] of covers) lay(brush, roomOf(room), cover, random);
  lay(brush, bar, barFloor, random);
  drawVents(brush);
  drawRug(brush, [25.3, 26.2, 4.6, 2.9], shade(74, 5), shade(168, 6));
  drawRug(brush, [9.6, 15.9, 4, 3.4], shade(35, 3), shade(117, 7));
  drawOriginSign(brush);
  drawLaneMarks(brush);
}
