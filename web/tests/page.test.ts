import { existsSync, readFileSync } from 'node:fs';
import { expect, test } from 'vitest';

// without one the browser asks for /favicon.ico, and the page forbids data:
test('the_page_brings_its_own_icon', () => {
  const page = readFileSync('index.html', 'utf8');
  const icon = /<link rel="icon"[^>]*href="\/([^"]+)"/.exec(page)?.[1];

  expect(icon).toMatch(/\.svg$/);
  expect(existsSync(`public/${icon}`)).toBe(true);
});
