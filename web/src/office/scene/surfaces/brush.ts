import { tone } from '../../tone';

export type Brush = CanvasRenderingContext2D | OffscreenCanvasRenderingContext2D;

type Point = readonly [x: number, y: number];

// level and lift count in 255ths, as the look was picked
export const shade = (level: number, lift = 2): string => tone(level / 255, lift / 255);

export function paintRect(
  brush: Brush,
  style: string | CanvasGradient,
  x: number,
  y: number,
  width: number,
  height: number,
): void {
  brush.fillStyle = style;
  brush.fillRect(x, y, width, height);
}

export function trace(brush: Brush, ...points: readonly Point[]): void {
  brush.beginPath();
  for (const [x, y] of points) brush.lineTo(x, y);
}
