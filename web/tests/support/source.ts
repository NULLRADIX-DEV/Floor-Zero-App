import { globSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const web = join(import.meta.dirname, '../..');

export const read = (file: string) => readFileSync(join(web, file), 'utf8');

export const sources = globSync('src/**/*.{svelte,css,ts}', { cwd: web }).map((file) =>
  file.replaceAll('\\', '/'),
);

export function findings(files: readonly string[], ...patterns: RegExp[]): string[] {
  return files.flatMap((file) =>
    patterns.flatMap((pattern) =>
      [...read(file).matchAll(pattern)].map(([found]) => `${file}: ${found.trim()}`),
    ),
  );
}
