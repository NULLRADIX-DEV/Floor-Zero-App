import type { Kit } from '../../kit';

export function computer(kit: Kit): void {
  kit.small(0, 0, 0, 0.3, 0.012, 0.21, 0.55, { finish: 'metal' });
  kit.at({ y: 0.01, z: -0.105, pitch: -0.35 }, () => {
    kit.small(0, 0, 0, 0.3, 0.2, 0.008, 0.5, { finish: 'metal' });
  });
}
