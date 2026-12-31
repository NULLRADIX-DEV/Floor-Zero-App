import { expect, test } from 'vitest';
import { findings, read, sources } from './support/source';

const tokensFile = 'src/look/tokens.css';
const others = sources.filter((file) => file !== tokensFile);

const table = {
  '--void': '#0c0c0d',
  '--surface': '#131315',
  '--line': '#242428',
  '--far': '#46464b',
  '--mid': '#84848b',
  '--near': '#fafafb',
  '--soft': 'color-mix(in oklab, var(--near) 68%, var(--void))',
  '--glass': 'rgba(12, 12, 13, 0.92)',
  '--edge': 'color-mix(in oklab, var(--near) 20%, transparent)',
  '--text-11': '11px',
  '--text-12': '12px',
  '--text-13': '13px',
  '--text-14': '14px',
  '--text-20': '20px',
  '--text-26': '26px',
  '--text-30': '30px',
  '--space-4': '4px',
  '--space-8': '8px',
  '--space-12': '12px',
  '--space-16': '16px',
  '--space-20': '20px',
  '--space-24': '24px',
  '--radius-4': '4px',
  '--radius-6': '6px',
  '--radius-12': '12px',
  '--radius-40': '40px',
  '--head': '64px',
  '--dock': '372px',
  '--dock-wide': '760px',
  '--sheet': '340px',
  '--sheet-wide': '640px',
  '--margin': '24px',
  '--box': '14px',
  '--bubble': '9px 14px',
  '--move-quick': '200ms',
  '--move': '420ms',
  '--move-slow': '900ms',
  '--ease': 'cubic-bezier(0.2, 1, 0.3, 1)',
  '--guard': '500ms',
};
const layers = ['stage', 'shade', 'foot', 'head', 'dock', 'sheet', 'flights', 'strip'];

const hexColor = /(?<!&)#(?:[0-9a-f]{8}|[0-9a-f]{6}|[0-9a-f]{3,4})(?![\w-])/gi;
const quotedHexColor = new RegExp(`(?<=['"\`][^'"\`\\n]*)${hexColor.source}`, 'gi');
const hexNumber = /(?<!\w)0x[0-9a-f]{6}(?!\w)/gi;
const colorFunction =
  /(?<![\w.-])(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch)\(|(?<![\w.-])color\(\s*(?:srgb|display|a98|prophoto|rec2020|xyz)/gi;
const namedColor = new RegExp(
  `(?<![\\w.-])(?:${[
    'aliceblue|antiquewhite|aqua|aquamarine|azure|beige|bisque|black|blanchedalmond|blue|blueviolet',
    'brown|burlywood|cadetblue|chartreuse|chocolate|coral|cornflowerblue|cornsilk|crimson|cyan',
    'dark(?:blue|cyan|goldenrod|gr[ae]y|green|khaki|magenta|olivegreen|orange|orchid|red|salmon)',
    'dark(?:seagreen|slateblue|slategr[ae]y|turquoise|violet)|deeppink|deepskyblue|dimgr[ae]y',
    'dodgerblue|firebrick|floralwhite|forestgreen|fuchsia|gainsboro|ghostwhite|gold|goldenrod|gr[ae]y',
    'green|greenyellow|honeydew|hotpink|indianred|indigo|ivory|khaki|lavender|lavenderblush|lawngreen',
    'lemonchiffon|light(?:blue|coral|cyan|goldenrodyellow|gr[ae]y|green|pink|salmon|seagreen|skyblue)',
    'light(?:slategr[ae]y|steelblue|yellow)|lime|limegreen|linen|magenta|maroon|mediumaquamarine',
    'medium(?:blue|orchid|purple|seagreen|slateblue|springgreen|turquoise|violetred)|midnightblue',
    'mintcream|mistyrose|moccasin|navajowhite|navy|oldlace|olive|olivedrab|orange|orangered|orchid',
    'palegoldenrod|palegreen|paleturquoise|palevioletred|papayawhip|peachpuff|peru|pink|plum|powderblue',
    'purple|rebeccapurple|red|rosybrown|royalblue|saddlebrown|salmon|sandybrown|seagreen|seashell',
    'sienna|silver|skyblue|slateblue|slategr[ae]y|snow|springgreen|steelblue|tan|teal|thistle|tomato',
    'turquoise|violet|wheat|white|whitesmoke|yellow|yellowgreen',
  ].join('|')})(?![\\w(-])`,
  'gi',
);

const time = /(?<![\w-])[\d.]*\d(?:ms|s)\b|cubic-bezier\(/gi;

test('every_token_of_the_table_exists', () => {
  const [usual] = read(tokensFile).split('}');
  const declared = [...usual!.matchAll(/(--[\w-]+):\s*([^;]+);/g)];
  const tokens = Object.fromEntries(
    declared.map(([, name, value]) => [name, value!.replace(/\s+/g, ' ')]),
  );

  expect(tokens).toMatchObject(table);

  const order = layers.map((layer) => Number(tokens[`--layer-${layer}`]));
  expect(order).toEqual(layers.map((_, index) => index));
});

test('only_tokens_name_colors', () => {
  const scripts = others.filter((file) => file.endsWith('.ts'));
  const markup = others.filter((file) => !file.endsWith('.ts'));

  expect(findings([tokensFile], hexColor)).not.toEqual([]);
  expect(others).toContain('src/look/base.css');
  expect(findings(scripts, quotedHexColor)).toEqual([]);
  expect(findings(markup, hexColor)).toEqual([]);
  expect(findings(others, hexNumber, colorFunction, namedColor)).toEqual([]);
});

test('only_tokens_name_times', () => {
  const styles = others.filter((file) => !file.endsWith('.ts'));

  expect(findings([tokensFile], time)).not.toEqual([]);
  expect(findings(styles, time)).toEqual([]);
});

test('build_holds_no_inline_script_or_style', () => {
  const page = read('dist/index.html');

  expect(page).toMatch(/<script\b[^>]*\ssrc="/);
  expect(page).toMatch(/<link\b[^>]*rel="stylesheet"/);
  expect(page).not.toMatch(/<script\b(?![^>]*\ssrc=)/i);
  expect(page).not.toMatch(/<style\b/i);
  expect(page).not.toMatch(/\s(?:style|on\w+)=/i);
  expect(page).not.toMatch(/\b(?:src|href)="(?:data:|https?:|\/\/)/i);
});
