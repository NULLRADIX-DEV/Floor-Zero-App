import type { Wall } from './plan';

export interface Figure {
  box: DOMRect;
  lit: boolean;
  marked: boolean;
}

export interface Scene {
  width: number;
  height: number;
  ratio: number;
  plan: DOMRect | null;
  figures: readonly Figure[];
}

export const figureSize = { width: 24, height: 32 } as const;

const wallGap = 6;
const figureGap = 4;

export function drawDots(
  canvas: HTMLCanvasElement,
  walls: readonly Wall[],
  { width, height, ratio, plan, figures }: Scene,
): void {
  canvas.width = Math.round(width * ratio);
  canvas.height = Math.round(height * ratio);
  const brush = canvas.getContext('2d')!;
  brush.setTransform(ratio, 0, 0, ratio, 0, 0);
  brush.clearRect(0, 0, width, height);
  if (!plan) return;

  const styles = getComputedStyle(canvas);
  const tone = (name: string) => styles.getPropertyValue(name).trim();
  const dot = (x: number, y: number, radius: number) => {
    brush.beginPath();
    brush.arc(x, y, radius, 0, 2 * Math.PI);
    brush.fill();
  };

  brush.fillStyle = tone('--far');
  for (const { from, to } of walls) {
    const x = plan.x + from.x * plan.width;
    const y = plan.y + from.y * plan.height;
    const wide = (to.x - from.x) * plan.width;
    const high = (to.y - from.y) * plan.height;
    const steps = Math.max(1, Math.round(Math.hypot(wide, high) / wallGap));
    for (let step = 0; step <= steps; step += 1)
      dot(x + (wide * step) / steps, y + (high * step) / steps, 1);
  }

  for (const { box, lit, marked } of figures) {
    const middle = box.x + box.width / 2;
    brush.fillStyle = tone(lit ? '--near' : '--mid');
    for (let y = figureGap / 2; y < box.height; y += figureGap)
      for (let x = -box.width / 2 + figureGap / 2; x < box.width / 2; x += figureGap)
        if (isBody(x, y)) dot(middle + x, box.y + y, lit ? 1.5 : 1.25);

    if (!marked) continue;
    brush.fillStyle = tone('--near');
    for (let part = 0; part < 28; part += 1) {
      const turn = (part / 28) * 2 * Math.PI;
      dot(middle + Math.cos(turn) * 20, box.y + box.height / 2 + Math.sin(turn) * 20, 1);
    }
  }
}

// head above, shoulders below
function isBody(x: number, y: number): boolean {
  const head = Math.hypot(x, y - 8) <= 7;
  const shoulders = y > 20 && Math.abs(x) <= (y > 24 ? 10 : 6);
  return head || shoulders;
}
