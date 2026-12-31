import { globSync } from 'node:fs';
import { expect, test } from 'vitest';
import { findings, read, sources } from './support/source';

const parts = sources.filter((file) => file.startsWith('src/parts/') && file.endsWith('.svelte'));

test('parts_take_their_sizes_from_the_tokens', () => {
  const size = /(?<!@(?:container|media)[^{]*)(?<![\w.-])(?![12]px)[\d.]*\d(?:px|r?em)\b/g;

  expect(parts).toContain('src/parts/Button.svelte');
  expect(findings(['src/look/tokens.css'], size)).not.toEqual([]);
  expect(findings(parts, size)).toEqual([]);
});

test('parts_mix_no_shades_of_their_own', () => {
  expect(findings(['src/look/tokens.css'], /\bcolor-mix\(/g)).not.toEqual([]);
  expect(findings(parts, /\bcolor-mix\(/g)).toEqual([]);
});

test('only_markdown_writes_html', () => {
  const writers = [/\{@html/g, /\b(?:inner|outer)HTML\b/g, /\binsertAdjacentHTML\b/g];

  expect(findings(sources, ...writers)).toEqual(['src/parts/Markdown.svelte: {@html']);
});

test('gallery_is_not_in_the_build', () => {
  const scripts = globSync('dist/assets/*.js', { cwd: `${import.meta.dirname}/..` });
  const built = scripts.map(read).join('');

  expect(read('src/gallery/Gallery.svelte')).toContain('Bausteine');
  expect(built).toContain('Floor Zero');
  expect(built).not.toContain('Bausteine');
});
