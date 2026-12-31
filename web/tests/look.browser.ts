import { expect, test } from 'vitest';
import tokens from '../src/look/tokens.css?raw';
import '../src/look/base.css';

type Color = readonly [red: number, green: number, blue: number];

const token = (name: string) => getComputedStyle(document.documentElement).getPropertyValue(name);

function shown(color: string): Color {
  const canvas = new OffscreenCanvas(1, 1).getContext('2d')!;
  canvas.fillStyle = color;
  canvas.fillRect(0, 0, 1, 1);
  const [red, green, blue] = canvas.getImageData(0, 0, 1, 1).data;
  return [red!, green!, blue!];
}

function luminance(color: Color): number {
  const [red, green, blue] = color.map((channel) => {
    const part = channel / 255;
    return part <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * red! + 0.7152 * green! + 0.0722 * blue!;
}

function contrast(one: string, other: string): number {
  const [dark, light] = [luminance(shown(one)), luminance(shown(other))].sort((a, b) => a - b);
  return (light! + 0.05) / (dark! + 0.05);
}

function fontFaces(rules: CSSRuleList): CSSFontFaceRule[] {
  return [...rules].flatMap((rule) =>
    rule instanceof CSSFontFaceRule
      ? [rule]
      : rule instanceof CSSImportRule
        ? fontFaces(rule.styleSheet!.cssRules)
        : [],
  );
}

function widthOf(settings: string): number {
  const text = document.createElement('span');
  text.textContent = 'Floor Zero';
  text.style.fontFamily = 'Roboto Flex Variable';
  text.style.fontVariationSettings = settings;
  document.body.append(text);
  const { width } = text.getBoundingClientRect();
  text.remove();
  return width;
}

test('only_grey_tones_are_allowed', () => {
  const names = [...tokens.matchAll(/(--[\w-]+):/g)].map(([, name]) => name!);
  const parts = [/#[0-9a-f]+/gi, /[\w-]+\([^()]*\)/g, /(?<![\w-])[a-z]+(?![\w-])/gi].flatMap(
    (kind) => tokens.match(kind) ?? [],
  );
  const colors = [...names.map(token), ...parts].filter((color) => CSS.supports('color', color));
  const tinted = colors.filter((color) => {
    const channels = shown(color);
    return Math.max(...channels) - Math.min(...channels) > 8;
  });

  expect(colors).toEqual(expect.arrayContaining(['--void', '--near', '--soft'].map(token)));
  expect(tinted).toEqual([]);
});

test.for(['--near', '--soft', '--mid'])('text_tones_reach_4_5_to_1 %s', (tone) => {
  for (const ground of ['--void', '--surface'])
    expect(contrast(token(tone), token(ground)), ground).toBeGreaterThanOrEqual(4.5);
});

test('fonts_come_from_the_package', async () => {
  const faces = [...document.styleSheets].flatMap((sheet) => fontFaces(sheet.cssRules));
  const families = ['Inter Variable', 'Roboto Flex Variable', 'Space Grotesk Variable'];
  const sources = faces.map((face) => face.style.getPropertyValue('src'));

  expect(new Set(faces.map((face) => face.style.fontFamily.replaceAll('"', '')))).toEqual(
    new Set(families),
  );
  for (const source of sources) {
    const address = new URL(/url\("?([^")]+)/.exec(source)![1]!, location.href);
    expect(address.origin).toBe(location.origin);
    expect(address.pathname).toContain('/@fontsource-variable/');
  }

  for (const family of families) {
    const loaded = await document.fonts.load(`16px "${family}"`, 'Floor Zero');
    expect(loaded.map((face) => face.status)).toContain('loaded');
  }
  expect(widthOf("'wght' 640, 'wdth' 78")).toBeLessThan(widthOf("'wght' 640, 'wdth' 88"));
});
