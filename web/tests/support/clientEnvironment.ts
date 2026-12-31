import type { Environment } from 'vitest/runtime';

// Node, but transformed for the client, so Svelte runs its browser build
export default {
  name: 'client-node',
  viteEnvironment: 'client',
  setup: () => ({ teardown() {} }),
} satisfies Environment;
