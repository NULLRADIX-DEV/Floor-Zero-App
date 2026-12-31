export type Random = () => number;

function hash(key: string): number {
  let value = 2166136261;
  for (let index = 0; index < key.length; index += 1)
    value = Math.imul(value ^ key.charCodeAt(index), 16777619);
  return value >>> 0;
}

export function randomOf(key: string): Random {
  let seed = hash(key);
  return () => {
    seed = (seed * 1664525 + 1013904223) >>> 0;
    return seed / 4294967296;
  };
}

export const between = (random: Random, from: number, to: number): number =>
  from + (to - from) * random();

const toHundredth = (value: number) => Math.round(value * 100) / 100;

export const pieceKey = (name: string, x: number, z: number): string =>
  `${name}:${toHundredth(x)}:${toHundredth(z)}`;
