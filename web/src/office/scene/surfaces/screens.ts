import type { ScreenKind } from '../../floor/shapes';
import type { Random } from '../../random';
import { paintRect, shade, trace, type Brush } from './brush';

export const screenKinds: readonly ScreenKind[] = [
  'editor',
  'website',
  'drawing',
  'numbers',
  'model',
  'film',
  'document',
  'terminal',
  'game',
];

const panel = { width: 512, height: 384 };
export const atlasColumns = 3;

type Painter = (brush: Brush, random: Random) => void;

const headline = (weight: number, size: number) => `${weight} ${size}px "Roboto Flex Variable"`;

function drawCode(
  brush: Brush,
  left: number,
  width: number,
  lineHeight: number,
  random: Random,
): void {
  for (let y = 6, indent = 0; y < panel.height; y += lineHeight) {
    indent = Math.max(0, Math.min(4, indent + ((random() * 3) | 0) - 1));
    paintRect(brush, shade(70), left, y, 8, lineHeight * 0.42);
    if (random() < 0.1) continue;
    let x = left + 24 + indent * 18;
    const end = x + 40 + random() * width * 0.6;
    while (x < end) {
      const word = 8 + random() * 44;
      const style = shade([245, 170, 120, 210][(random() * 4) | 0]!);
      paintRect(brush, style, x, y, word, lineHeight * 0.42);
      x += word + 7;
    }
  }
}

const drawEditor: Painter = (brush, random) => {
  paintRect(brush, shade(24), 0, 0, 92, panel.height);
  for (let index = 0; index < 24; index += 1) {
    const style = shade(index === 5 ? 230 : 90);
    paintRect(brush, style, 12 + (index % 4 ? 12 : 0), 10 + index * 16, 30 + random() * 34, 6);
  }
  drawCode(brush, 104, 396, 14, random);
};

const drawWebsite: Painter = (brush) => {
  paintRect(brush, shade(32), 0, 0, panel.width, 26);
  paintRect(brush, shade(60), 80, 7, 300, 13);
  brush.fillStyle = shade(245);
  brush.font = headline(800, 74);
  brush.fillText('SHOP', 34, 130);
  for (let index = 0; index < 3; index += 1)
    paintRect(brush, shade(120), 36, 150 + index * 14, 210 - index * 40, 6);
  brush.fillStyle = shade(240);
  brush.beginPath();
  brush.roundRect(36, 206, 96, 28, 14);
  brush.fill();
  for (let index = 0; index < 3; index += 1) {
    paintRect(brush, shade(34 + index * 12), 36 + index * 152, 262, 138, 104);
    paintRect(brush, shade(170), 48 + index * 152, 336, 80, 7);
  }
  paintRect(brush, shade(48), 300, 56, 180, 180);
  brush.strokeStyle = shade(200);
  brush.lineWidth = 3;
  brush.beginPath();
  brush.arc(390, 146, 58, 0, Math.PI * 2);
  brush.moveTo(330, 146);
  brush.lineTo(450, 146);
  brush.moveTo(390, 86);
  brush.lineTo(390, 206);
  brush.stroke();
};

const drawDrawing: Painter = (brush, random) => {
  paintRect(brush, shade(26), 0, 0, 56, panel.height);
  paintRect(brush, shade(26), 420, 0, 92, panel.height);
  for (let index = 0; index < 9; index += 1)
    paintRect(brush, shade(110), 18, 20 + index * 32, 18, 18);
  paintRect(brush, shade(214), 110, 50, 250, 280);
  brush.fillStyle = shade(20);
  trace(
    brush,
    [150, 280],
    [150, 100],
    [190, 100],
    [270, 220],
    [270, 100],
    [310, 100],
    [310, 280],
    [270, 280],
    [190, 160],
    [190, 280],
  );
  brush.fill();
  brush.strokeStyle = shade(130);
  brush.lineWidth = 1.5;
  brush.strokeRect(140, 90, 180, 200);
  brush.fillStyle = shade(250);
  for (const [x, y] of [
    [140, 90],
    [320, 90],
    [140, 290],
    [320, 290],
  ] as const)
    brush.fillRect(x - 4, y - 4, 8, 8);
  for (let index = 0; index < 12; index += 1)
    paintRect(brush, shade(90), 434, 18 + index * 28, 30 + random() * 34, 7);
};

const drawNumbers: Painter = (brush, random) => {
  paintRect(brush, shade(200), 20, 18, 130, 12);
  brush.font = headline(700, 34);
  for (const [index, value] of ['24', '3', '96 %'].entries()) {
    brush.fillStyle = shade(28);
    brush.beginPath();
    brush.roundRect(20 + index * 160, 46, 148, 66, 8);
    brush.fill();
    brush.fillStyle = shade(245);
    brush.fillText(value, 34 + index * 160, 92);
  }
  paintRect(brush, shade(24), 20, 128, 300, 230);
  brush.strokeStyle = shade(60);
  for (let index = 0; index < 5; index += 1) {
    trace(brush, [30, 160 + index * 44], [310, 160 + index * 44]);
    brush.stroke();
  }
  brush.strokeStyle = shade(245);
  brush.lineWidth = 4;
  brush.beginPath();
  for (let index = 0; index <= 20; index += 1)
    brush.lineTo(32 + index * 13.5, 320 - index * 6 - Math.sin(index * 0.9) * 22);
  brush.stroke();
  for (let index = 0; index < 9; index += 1) {
    const height = 40 + random() * 170;
    paintRect(brush, shade(120 + index * 14), 340 + index * 17, 352 - height, 12, height);
  }
};

const drawModel: Painter = (brush) => {
  brush.strokeStyle = shade(52);
  brush.lineWidth = 1;
  for (let index = -12; index < 13; index += 1) {
    trace(brush, [256 + index * 30, 180], [256 + index * 110, 384]);
    brush.stroke();
  }
  for (let index = 0; index < 9; index += 1) {
    const y = 180 + index * index * 3.2;
    trace(brush, [0, y], [panel.width, y]);
    brush.stroke();
  }
  brush.strokeStyle = shade(235);
  brush.lineWidth = 1.6;
  for (let ring = 0; ring < 9; ring += 1)
    for (let slice = 0; slice < 14; slice += 1) {
      brush.beginPath();
      brush.moveTo(...meshPoint(ring, slice));
      brush.lineTo(...meshPoint(ring + 1, slice));
      brush.moveTo(...meshPoint(ring, slice));
      brush.lineTo(...meshPoint(ring, slice + 1));
      brush.stroke();
    }
};

// a lumpy ball, turned and seen in perspective
function meshPoint(ring: number, slice: number): [number, number] {
  const down = (ring / 9) * Math.PI;
  const round = (slice / 14) * Math.PI * 2;
  const radius = 1.25 + 0.16 * Math.sin(round * 3 + down * 4);
  const x = Math.sin(down) * Math.cos(round) * radius;
  const y = Math.cos(down) * radius;
  const z = Math.sin(down) * Math.sin(round) * radius;
  const depth = -x * 0.6 + z * 0.8 + 5;
  return [256 + ((x * 0.8 + z * 0.6) / depth) * 420, 190 - ((y - 0.2) / depth) * 420];
}

const drawFilm: Painter = (brush, random) => {
  const sky = brush.createLinearGradient(0, 0, 0, 210);
  sky.addColorStop(0, shade(60));
  sky.addColorStop(0.6, shade(190));
  sky.addColorStop(0.62, shade(40));
  sky.addColorStop(1, shade(18));
  paintRect(brush, sky, 90, 12, 332, 196);
  brush.fillStyle = shade(8);
  trace(brush, [90, 150], [180, 80], [240, 128], [320, 60], [422, 140], [422, 150]);
  brush.fill();
  brush.fillStyle = shade(250);
  brush.beginPath();
  brush.arc(250, 66, 20, 0, Math.PI * 2);
  brush.fill();
  drawTracks(brush, random);
};

function drawTracks(brush: Brush, random: Random): void {
  for (const [row, level] of [80, 130, 60, 170, 100].entries())
    for (let x = 10; x < 490;) {
      const length = 30 + random() * 90;
      paintRect(brush, shade(level), x, 226 + row * 30, length, 24);
      if (row > 2) drawWave(brush, x, 238 + row * 30, length, random);
      x += length + 3;
    }
}

function drawWave(
  brush: Brush,
  left: number,
  middle: number,
  length: number,
  random: Random,
): void {
  brush.fillStyle = shade(230);
  for (let x = 0; x < length; x += 3) {
    const height = random() * 18;
    brush.fillRect(left + x, middle - height / 2, 1.5, height);
  }
}

const drawDocument: Painter = (brush, random) => {
  paintRect(brush, shade(228), 96, 0, 320, panel.height);
  brush.fillStyle = shade(24);
  brush.font = headline(700, 24);
  brush.fillText('Notizen', 124, 46);
  for (let index = 0; index < 23; index += 1)
    if (index % 7 !== 6)
      paintRect(brush, shade(120), 124, 68 + index * 13.5, 170 + random() * 90, 5);
};

const drawTerminal: Painter = (brush, random) => drawCode(brush, 12, 490, 13, random);

const drawGame: Painter = (brush) => {
  paintRect(brush, shade(5, 1), 0, 0, panel.width, panel.height);
  for (let row = 0; row < 4; row += 1)
    for (let column = 0; column < 8; column += 1) drawInvader(brush, column, row);
  paintRect(brush, shade(250), 236, 338, 40, 10);
  brush.fillRect(251, 328, 10, 12);
  brush.font = '700 24px "Space Grotesk Variable"';
  brush.fillText('09480', 20, 32);
};

function drawInvader(brush: Brush, column: number, row: number): void {
  const x = 70 + column * 48;
  const y = 60 + row * 40;
  paintRect(brush, shade(230 - row * 40), x, y, 24, 8);
  brush.fillRect(x + 6, y - 7, 12, 22);
  brush.fillRect(x - 4, y + 8, 6, 9);
  brush.fillRect(x + 22, y + 8, 6, 9);
}

const painters: Record<ScreenKind, Painter> = {
  editor: drawEditor,
  website: drawWebsite,
  drawing: drawDrawing,
  numbers: drawNumbers,
  model: drawModel,
  film: drawFilm,
  document: drawDocument,
  terminal: drawTerminal,
  game: drawGame,
};

export function drawScreens(brush: Brush, width: number, height: number, random: Random): void {
  brush.save();
  brush.scale(width / (panel.width * atlasColumns), height / (panel.height * atlasColumns));
  for (const [index, kind] of screenKinds.entries()) {
    brush.save();
    brush.translate(
      (index % atlasColumns) * panel.width,
      Math.floor(index / atlasColumns) * panel.height,
    );
    brush.beginPath();
    brush.rect(0, 0, panel.width, panel.height);
    brush.clip();
    paintRect(brush, shade(15), 0, 0, panel.width, panel.height);
    painters[kind](brush, random);
    brush.restore();
  }
  brush.restore();
}
