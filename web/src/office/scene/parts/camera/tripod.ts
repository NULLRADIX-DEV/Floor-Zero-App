import type { Kit } from '../../kit';

export function tripod(kit: Kit, height: number, spread: number, turn: number): void {
  for (let leg = 0; leg < 3; leg += 1) {
    const angle = (leg * Math.PI * 2) / 3 + turn;
    const foot = [Math.cos(angle) * spread, 0, Math.sin(angle) * spread] as const;
    kit.tube([[0, height, 0], foot], 0.013, 0.5, { finish: 'metal', steps: 2 });
  }
}
