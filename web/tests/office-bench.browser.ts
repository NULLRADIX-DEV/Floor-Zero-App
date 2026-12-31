import { beforeAll, describe, expect, test } from 'vitest';
import { page } from 'vitest/browser';
import { crowd } from '../bench/crowd';
import { lookup } from '../bench/lookup';
import '../bench/main';
import index from '../index.html?raw';
import config from '../vite.config.ts?raw';

const sources = import.meta.glob<string>('../src/**/*.{ts,svelte}', {
  query: '?raw',
  import: 'default',
  eager: true,
});

const template = [
  'Helena Voss',
  'Ruben Thaler',
  'Kai Nowak',
  'Jonas Weidt',
  'Nadja Roth',
  'Timo Krug',
  'Paul Ebner',
  'Mira Stein',
];

async function greys(base64: string): Promise<number> {
  const image = new Image();
  image.src = `data:image/png;base64,${base64}`;
  await image.decode();
  const context = new OffscreenCanvas(image.width, image.height).getContext('2d')!;
  context.drawImage(image, 0, 0);
  const { data } = context.getImageData(0, 0, image.width, image.height);
  return new Set(data.filter((_, byte) => byte % 4 === 0)).size;
}

describe('office bench', () => {
  beforeAll(async () => {
    await page.viewport(640, 360);
    await window.bench.ready;
  });

  test('bench_is_not_part_of_the_build', () => {
    // Vite builds index.html alone as long as no further input is named
    expect(config).not.toMatch(/\binput\s*:/);
    expect(index).not.toContain('bench');
    const reaching = Object.entries(sources).filter(([, text]) =>
      /(from|import\()\s*'[^']*\/bench\//.test(text),
    );
    expect(reaching.map(([path]) => path)).toEqual([]);
  });

  test('one_piece_stands_alone', async () => {
    const pictureOf = async (kind: 'plant' | 'roundTable', index: number) => {
      await window.bench.piece(kind, index, 'solid');
      return page.screenshot({ save: false });
    };
    const plant = await pictureOf('plant', 0);

    expect([...document.body.children].map((child) => child.tagName)).toEqual(['CANVAS']);
    expect(await greys(plant)).toBeGreaterThan(20);
    // each piece gives its own picture, so it is neither the office nor always the same one
    expect(await pictureOf('plant', 1)).not.toBe(plant);
    expect(await pictureOf('roundTable', 0)).not.toBe(plant);
    expect(await pictureOf('plant', 0)).toBe(plant);
  });

  test('missing_part_says_what_is_missing', async () => {
    await expect(lookup({}, '../src/office/scene/scene.ts')).rejects.toThrow(
      'needs web/src/office/scene/scene.ts',
    );
    await expect(window.bench.piece('plant', 999, 'solid')).rejects.toThrow(
      'there is no piece plant:999',
    );
    await expect(window.bench.surface('ceiling')).rejects.toThrow('there is no surface ceiling');
  });

  test('crowd_holds_no_foreign_names', () => {
    const names = crowd.people.map((person) => person.name);
    const numbered = Array.from({ length: 22 }, (_, index) => `Person ${index + 9}`);

    expect([...names].sort()).toEqual([...template, ...numbered].sort());
    const words = [crowd.plan?.title, ...crowd.people.map((person) => person.doing)].join(' ');
    expect(words.match(/\w+\/\w+/g)?.filter((word) => !word.startsWith('acme/'))).toEqual([]);
  });
});
