import { cdp } from 'vitest/browser';

// a test can leave a finger emulated on its page, which hides the key lists of the next file
await (cdp() as unknown as { send(method: string, params: object): Promise<void> }).send(
  'Emulation.setTouchEmulationEnabled',
  { enabled: false },
);
