const channel = (value: number) =>
  Math.round(Math.min(Math.max(value * 255, 0), 255))
    .toString(16)
    .padStart(2, '0');

export function tone(value: number, lift = 2 / 255): string {
  const base = channel(value);
  return `#${base}${base}${channel(value + lift)}`;
}

export const linear = (value: number): number =>
  value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
