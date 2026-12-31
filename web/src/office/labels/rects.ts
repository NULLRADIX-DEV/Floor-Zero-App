export interface Rect {
  left: number;
  top: number;
  right: number;
  bottom: number;
}

export interface Size {
  width: number;
  height: number;
}

export const clamp = (value: number, low: number, high: number) =>
  Math.max(low, Math.min(value, high));

// x middle, y lower edge
export const standing = (x: number, y: number, { width, height }: Size): Rect => ({
  left: x - width / 2,
  top: y - height,
  right: x + width / 2,
  bottom: y,
});

export const overlaps = (a: Rect, b: Rect) =>
  a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;

export const inside = (rect: Rect, view: Rect) =>
  rect.left >= view.left &&
  rect.top >= view.top &&
  rect.right <= view.right &&
  rect.bottom <= view.bottom;

export const widened = (rect: Rect, x: number, y: number): Rect => ({
  left: rect.left - x,
  top: rect.top - y,
  right: rect.right + x,
  bottom: rect.bottom + y,
});

export const joined = (a: Rect, b: Rect): Rect => ({
  left: Math.min(a.left, b.left),
  top: Math.min(a.top, b.top),
  right: Math.max(a.right, b.right),
  bottom: Math.max(a.bottom, b.bottom),
});
