import { svelte } from '@sveltejs/vite-plugin-svelte';
import { playwright } from '@vitest/browser-playwright';
import { availableParallelism } from 'node:os';
import type { Plugin, ProxyOptions } from 'vite';
import { defineConfig, type TestProjectInlineConfiguration } from 'vitest/config';
import { EveryFileRan } from './tests/support/everyFileRan.ts';

const hostUrl = process.env.FLOORZERO_URL;

function proxyTo(url: string): Record<string, ProxyOptions> {
  const host = new URL(url).origin;
  const toHost: ProxyOptions = { target: host, changeOrigin: true, headers: { origin: host } };
  return {
    '/enter': toHost,
    '/api': toHost,
    '/files': toHost,
    '/live': { ...toHost, ws: true },
  };
}

const isCi = process.env.CI !== undefined;
const bundledChromium = isCi && process.platform === 'linux';

// each test page draws the office, more of them than this only wait for one another
const pages = Math.max(2, Math.min(4, Math.floor(availableParallelism() / 2)));

function browserProject(
  name: string,
  include: string,
  groupOrder: number,
  maxWorkers = 1,
): TestProjectInlineConfiguration {
  return {
    extends: true,
    test: {
      name,
      include: [include],
      setupFiles: ['./tests/support/noTouch.ts'],
      // the minute Vitest gives a test page to get ready is short on a busy machine
      env: { VITEST_BROWSER_IFRAME_TIMEOUT: '180000' },
      fileParallelism: maxWorkers > 1,
      maxWorkers,
      // one project after the other, they have different numbers of workers
      sequence: { groupOrder },
      browser: {
        enabled: true,
        headless: true,
        // a busy or small machine can take more than the minute to open its page
        connectTimeout: 180_000,
        provider: playwright({
          // the CI machines have no graphics card
          launchOptions: {
            ...(bundledChromium ? {} : { channel: 'chrome' }),
            ...(isCi ? { args: ['--enable-unsafe-swiftshader'] } : {}),
          },
        }),
        instances: [{ browser: 'chromium' }],
        viewport: { width: 1440, height: 900 },
        expect: {
          toMatchScreenshot: { comparatorOptions: { allowedMismatchedPixelRatio: 0.002 } },
        },
      },
    },
  };
}

const noSampleBuild: Plugin = {
  name: 'no-sample-build',
  apply: 'build',
  config(_config, { mode }) {
    if (mode === 'sample')
      throw new Error('The sample company is for development only, build without --mode sample.');
  },
};

export default defineConfig({
  plugins: [svelte({ configFile: false }), noSampleBuild],
  build: { assetsInlineLimit: 0 },
  // a package found only while the tests run reloads the page, and files get lost
  optimizeDeps: {
    include: [
      '@microsoft/signalr',
      'axe-core',
      'markdown-it',
      'three',
      'three/addons/geometries/RoundedBoxGeometry.js',
      'three/addons/utils/BufferGeometryUtils.js',
    ],
  },
  server: {
    host: '127.0.0.1',
    proxy: hostUrl ? proxyTo(hostUrl) : {},
  },
  test: {
    reporters: ['default', new EveryFileRan()],
    projects: [
      {
        extends: true,
        resolve: { conditions: ['browser'] },
        test: {
          name: 'logic',
          include: ['tests/*.test.ts'],
          // the browser build of Svelte, the server build has no reactivity
          environment: './tests/support/clientEnvironment.ts',
          // some tests walk through thousands of steps, a small machine needs longer
          testTimeout: 30_000,
        },
      },
      browserProject('browser', 'tests/*.browser.ts', 1, pages),
      browserProject('looks', 'tests/looks/*.look.ts', 2),
    ],
  },
});
