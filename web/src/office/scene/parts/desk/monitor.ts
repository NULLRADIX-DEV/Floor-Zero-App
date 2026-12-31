import type { ScreenKind } from '../../../floor/shapes';
import type { Kit, Place } from '../../kit';

const frame = { width: 0.018, height: 0.02 };

export interface Monitor {
  width: number;
  height: number;
  screen: ScreenKind;
  owner: string;
}

function panel(kit: Kit, { width, height, screen, owner }: Monitor): void {
  kit.box(0, 0, 0.012, width, height, 0.022, 0.07, { finish: 'gloss', edge: 0.75 });
  kit.small(0, height * 0.2, 0.034, width * 0.4, height * 0.5, 0.026, 0.1);
  for (let index = 0; index < 5; index += 1) {
    const y = height * 0.36 + index * 0.018;
    kit.line([-width * 0.12, y, 0.048], [width * 0.12, y, 0.048], 0.2, true);
  }
  const lens = { finish: 'glow', sides: 8, steps: 6, stretch: [1, 1, 0.3] } as const;
  kit.ball(0, height * 0.72, 0.026, 0.014, 0.9, lens);
  const glass = [width - frame.width, height - frame.height] as const;
  kit.screen(screen, 0, height / 2, -0.0005, ...glass, { yaw: Math.PI, owner });
}

export function monitor(kit: Kit, place: Place, what: Monitor): void {
  kit.at(place, () => {
    kit.small(0, 0, 0.02, 0.24, 0.012, 0.17, 0.3, { finish: 'metal' });
    kit.small(0, 0.01, 0.05, 0.045, 0.2, 0.02, 0.4, { finish: 'metal' });
    kit.at({ y: 0.13, pitch: 0.06 }, () => panel(kit, what));
  });
}
