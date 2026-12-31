import { rectOf, type Place } from './place';
import { glide, timing } from './timing';

interface Point {
  x: number;
  y: number;
}

interface Dot {
  late: number;
  lane: number;
  light: number;
}

interface Stream {
  from: Point;
  to: Point;
  dots: Dot[];
  started: number;
}

const atOnce = 4;
const dotCount = 60;
const dotSize = 1.5;
const bend = 0.12;
const spread = 14;

let streams: Stream[] = [];

export function flow({ from, to }: { from: Place; to: Place }): void {
  const [start, goal] = [rectOf(from), rectOf(to)];
  if (!start || !goal || timing().slow === 0 || streams.length >= atOnce) return;

  streams.push({
    from: centerOf(start),
    to: centerOf(goal),
    dots: Array.from({ length: dotCount }, (_, index) => ({
      late: index / dotCount,
      lane: Math.random() - 0.5,
      light: 0.4 + 0.6 * Math.random(),
    })),
    started: clock(),
  });
  if (streams.length === 1) run();
}

const clock = () => Number(document.timeline.currentTime);

function centerOf({ left, top, width, height }: DOMRect): Point {
  return { x: left + width / 2, y: top + height / 2 };
}

function run(): void {
  const canvas = document.createElement('canvas');
  canvas.ariaHidden = 'true';
  Object.assign(canvas.style, {
    position: 'fixed',
    inset: '0',
    width: '100%',
    height: '100%',
    zIndex: 'var(--layer-strip)',
    pointerEvents: 'none',
  });
  document.body.append(canvas);

  const brush = canvas.getContext('2d')!;
  const color = getComputedStyle(document.documentElement).getPropertyValue('--near');

  requestAnimationFrame(function draw() {
    const now = clock();
    const { move, slow } = timing();
    streams = slow === 0 ? [] : streams.filter(({ started }) => now < started + move + slow);
    if (streams.length === 0) return canvas.remove();

    canvas.width = innerWidth * devicePixelRatio;
    canvas.height = innerHeight * devicePixelRatio;
    brush.scale(devicePixelRatio, devicePixelRatio);
    brush.fillStyle = color;
    for (const stream of streams) paint(brush, stream, now - stream.started);
    requestAnimationFrame(draw);
  });
}

function paint(brush: CanvasRenderingContext2D, { from, to, dots }: Stream, age: number): void {
  const { move, slow } = timing();
  const way = { x: to.x - from.x, y: to.y - from.y };
  const length = Math.hypot(way.x, way.y) || 1;

  for (const { late, lane, light } of dots) {
    const part = (age - late * move) / slow;
    if (part <= 0 || part >= 1) continue;
    const done = glide(part);
    const arch = Math.sin(done * Math.PI);
    const aside = arch * (length * bend + lane * spread * 2);

    brush.globalAlpha = light * Math.min(1, part * 8, (1 - part) * 3);
    brush.beginPath();
    brush.arc(
      from.x + way.x * done + (way.y / length) * aside,
      from.y + way.y * done - (way.x / length) * aside,
      dotSize / 2,
      0,
      Math.PI * 2,
    );
    brush.fill();
  }
}
