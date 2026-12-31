import { expect, test } from 'vitest';
import { toHtml } from '../src/parts/markdown';

const tags = (html: string) => [...html.matchAll(/<([a-z][a-z0-9]*)/gi)].map(([, name]) => name);

const anchor = (name: string, address: string) =>
  `<a href="${address}" title="${address}" target="_blank" rel="noopener noreferrer">${name}</a>`;

test.for([
  '<img src=x onerror=alert(1)>',
  '<script>alert(1)</script>',
  'Davor <b onclick="alert(1)">fett</b> danach',
  '<iframe src="/api/alive"></iframe>',
  '- <svg onload=alert(1)>',
  '| Name |\n|---|\n| <img src=x onerror=alert(1)> |',
  '```<script>\n</code></pre><script>alert(1)</script>\n```',
  '`<style>*{display:none}</style>`',
  '# <a href="/api/alive">Klick</a>',
])('html_of_an_agent_stays_text %s', (text) => {
  const html = toHtml(text);
  const own = ['p', 'ul', 'li', 'h3', 'pre', 'code', 'div', 'table', 'thead', 'tbody', 'tr'];

  expect(html).toContain('&lt;');
  expect(tags(html).filter((tag) => ![...own, 'th', 'td'].includes(tag!))).toEqual([]);
});

test.for([
  '[a](javascript:alert(1))',
  '[a](JaVaScRiPt:alert(1))',
  '[a](java&#115;cript:alert(1))',
  '[a](<\tjavascript:alert(1)>)',
  '[a](vbscript:x)',
  '[a](data:text/html,<script>alert(1)</script>)',
  '[a](data:image/png;base64,AAAA)',
  '[a](file:///C:/work/shop)',
  '[a](blob:1)',
  '[a](//example.org)',
  '[a](/api/alive)',
  '[a](#top)',
  '[a](http:api)',
  '[a][b]\n\n[b]: javascript:alert(1)',
  '<javascript:alert(1)>',
  '![a](javascript:alert(1))',
])('script_link_is_no_link %s', (text) => {
  expect(toHtml(text)).not.toMatch(/<a\b|<img\b|href=/);
});

test.for([
  ['[Seite](https://example.org/a?b=1&c=2)', 'https://example.org/a?b=1&amp;c=2', 'Seite'],
  ['Siehe http://example.org.', 'http://example.org', 'http://example.org'],
  ['[Post](mailto:ada@example.org)', 'mailto:ada@example.org', 'Post'],
  ['ada@example.org', 'mailto:ada@example.org', 'ada@example.org'],
] as const)('allowed_link_opens_in_a_new_tab %s', ([text, address, name]) => {
  expect(toHtml(text)).toContain(anchor(name, address));
});

test('foreign_picture_is_not_loaded', () => {
  const address = 'https://example.org/plan.png';
  const link = (name: string, to = address) => `<p>${anchor(name, to)}</p>\n`;

  expect(toHtml(`![Skizze <1>](${address} "Titel")`)).toBe(link('Skizze &lt;1&gt;'));
  expect(toHtml(`![](${address})`)).toBe(link('Bild'));
  expect(toHtml(`[![Skizze](${address})](https://example.org)`)).toBe(
    link('Skizze', 'https://example.org'),
  );
});

test('picture_after_a_linked_picture_keeps_its_link', () => {
  const picture = '![Skizze](https://example.org/plan.png)';

  expect(toHtml(`[${picture}](https://example.org) ${picture}`)).toBe(
    `<p>${anchor('Skizze', 'https://example.org')} ${anchor('Skizze', 'https://example.org/plan.png')}</p>\n`,
  );
});

test.for([
  ['https://example.org/konto', 'https://example.org/konto'],
  ['example.org', 'example.org'],
  ['www.example.org/a', 'www.example.org/a'],
  ['ada@example.org', 'ada@example.org'],
  ['**example.org**', '<strong>example.org</strong>'],
  ['`example.org`', '<code>example.org</code>'],
  ['Konto bei example.org', 'Konto bei example.org'],
  ['example\u2024org', 'example\u2024org'],
  ['example\ufeff.\ufefforg', 'example\ufeff.\ufefforg'],
  ['https://example.com/x/y', 'https://example.com/x/y'],
] as const)('link_never_names_another_address %s', ([name, shown]) => {
  const address = 'https://example.com/x';

  expect(toHtml(`[${name}](${address})`)).toBe(`<p>${shown} ${anchor(address, address)}</p>\n`);
});

test('link_may_name_its_own_address', () => {
  expect(toHtml('[example.org](https://example.org/)')).toContain(
    anchor('example.org', 'https://example.org/'),
  );
});

test.for([
  ['https://xn--80ak6aa92e.com', 'https://xn--80ak6aa92e.com'],
  ['https://\u0430pple.com', 'https://xn--pple-43d.com'],
  ['<https://\u0430pple.com>', 'https://xn--pple-43d.com'],
] as const)('address_in_foreign_letters_is_shown_as_it_opens %s', ([text, address]) => {
  expect(toHtml(text)).toBe(`<p>${anchor(address, address)}</p>\n`);
});

test('file_name_is_no_link', () => {
  expect(toHtml('README.md, build.sh und src/summe.py')).toBe(
    '<p>README.md, build.sh und src/summe.py</p>\n',
  );
});

test('table_needs_no_inline_style', () => {
  const html = toHtml('| Datei | Zeilen |\n|:---:|---:|\n| summe.cs | 12 |');

  expect(html).not.toContain('style=');
  expect(html).toContain('<td class="center">summe.cs</td>');
  expect(html).toContain('<td class="right">12</td>');
  expect(html).toMatch(/^<div class="wide"><table>[^]*<\/table>\s*<\/div>/);
});

test('headings_stand_below_those_of_the_app_without_a_gap', () => {
  expect(toHtml('# Eins\n\n#### Vier\n\n# Eins')).toBe(
    '<h3>Eins</h3>\n<h4>Vier</h4>\n<h3>Eins</h3>\n',
  );
  expect(toHtml('### Drei')).toBe('<h3>Drei</h3>\n');
  expect(toHtml('# 1\n## 2\n### 3\n#### 4\n##### 5')).toContain('<h6>4</h6>\n<h6>5</h6>');
});

test.for([
  ['https://de.example.org/wiki/Köln_am_Rhein', 'K%C3%B6ln_am_Rhein', 'Köln_am_Rhein'],
  ['https://example.org/%c3%9cbersicht', '%c3%9cbersicht', 'Übersicht'],
  ['https://example.org/a\u202Eb', 'a%E2%80%AEb', 'a%E2%80%AEb'],
  ['https://example.org/\u0430%2Fb', '%D0%B0%2Fb', '%D0%B0%2Fb'],
] as const)('bare_address_shows_only_umlauts_readable %s', ([text, opened, shown]) => {
  const start = text.slice(0, text.lastIndexOf('/') + 1);

  expect(toHtml(text)).toBe(`<p>${anchor(start + shown, start + opened)}</p>\n`);
});
