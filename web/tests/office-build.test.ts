import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { expect, test } from 'vitest';

interface Chunk {
  file: string;
  imports?: string[];
  isDynamicEntry?: boolean;
}

const hasThree = (folder: string, chunk: Chunk) =>
  readFileSync(join(folder, chunk.file), 'utf8').includes('THREE.WebGLRenderer');

test('first_script_of_the_build_is_free_of_three', { timeout: 60_000 }, () => {
  const folder = mkdtempSync(join(tmpdir(), 'floorzero-build-'));
  try {
    execFileSync(
      process.execPath,
      ['node_modules/vite/bin/vite.js', 'build', '--manifest', '--outDir', folder, '--emptyOutDir'],
      // inside vitest the mode is test, then the sample company would be built in
      { env: { ...process.env, NODE_ENV: 'production' }, stdio: 'pipe' },
    );
    const manifest = JSON.parse(
      readFileSync(join(folder, '.vite/manifest.json'), 'utf8'),
    ) as Record<string, Chunk>;

    const first = new Set(['index.html']);
    for (const name of first)
      for (const imported of manifest[name]!.imports ?? []) first.add(imported);
    expect([...first].filter((name) => hasThree(folder, manifest[name]!))).toEqual([]);

    const office = manifest['src/office/mount.ts']!;
    expect(office.isDynamicEntry).toBe(true);
    expect(hasThree(folder, office)).toBe(true);
  } finally {
    rmSync(folder, { recursive: true, force: true });
  }
});
