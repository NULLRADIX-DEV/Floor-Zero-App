import { ExtrudeGeometry, Shape, Vector2 } from 'three';
import type { Kit, PieceBuilder } from '../kit';

const side = [
  [-0.4, 0],
  [0.36, 0],
  [0.36, 0.82],
  [0.44, 0.9],
  [0.4, 0.98],
  [0.14, 1.04],
  [0.02, 1.56],
  [0.16, 1.62],
  [0.16, 1.86],
  [-0.4, 1.86],
] as const;

const screenLean = -0.22;

function cheek(kit: Kit, x: number): void {
  const outline = new Shape(side.map(([depth, height]) => new Vector2(depth, height)));
  const board = new ExtrudeGeometry(outline, { depth: 0.03, bevelEnabled: false });
  kit.at({ x }, () => {
    kit.add(board, 0.1, { finish: 'gloss', edge: 0.95, turn: [0, -Math.PI / 2, 0] });
  });
}

function controls(kit: Kit): void {
  kit.box(0, -0.03, 0, 0.65, 0.035, 0.34, 0.2, { edge: 0.6 });
  kit.cylinder(-0.17, 0.005, 0, 0.03, 0.026, 0.012, 0.1, { sides: 14 });
  kit.cylinder(-0.17, 0.01, 0, 0.006, 0.006, 0.09, 0.7, { finish: 'metal', edge: 0 });
  kit.ball(-0.17, 0.115, 0, 0.024, 0.95, { finish: 'gloss' });
  for (let index = 0; index < 6; index += 1) {
    const x = 0.02 + (index % 3) * 0.07;
    const z = -0.04 + Math.floor(index / 3) * 0.075;
    const tone = index % 2 ? 0.9 : 0.45;
    kit.cylinder(x, 0.004, z, 0.022, 0.02, 0.014, tone, { finish: 'gloss', sides: 14 });
  }
}

function display(kit: Kit): void {
  kit.box(0, -0.25, -0.03, 0.63, 0.5, 0.03, 0.02, { edge: 0.5, turn: [screenLean, 0, 0] });
  kit.screen('game', 0, 0, 0.005, 0.52, 0.42, { pitch: screenLean });
}

function coinDoor(kit: Kit, x: number): void {
  kit.small(x, 0.34, 0.345, 0.11, 0.16, 0.008, 0.3, { finish: 'metal' });
  kit.ball(x, 0.44, 0.352, 0.008, 2, { finish: 'glow', sides: 6, steps: 5 });
}

const arcade: PieceBuilder<'arcade'> = (kit) => {
  for (const x of [-0.355, 0.355]) cheek(kit, x);
  kit.box(0, 0, -0.03, 0.65, 0.82, 0.74, 0.07, { edge: 0.3 });
  kit.box(0, 0.8, -0.2, 0.65, 1.05, 0.38, 0.06, { edge: 0 });
  kit.at({ y: 0.93, z: 0.24, pitch: 0.18 }, () => controls(kit));
  kit.at({ y: 1.3, z: 0.085 }, () => display(kit));
  kit.box(0, 1.64, 0.145, 0.63, 0.2, 0.02, 0.85, { finish: 'glow', edge: 0.8 });
  for (const x of [-0.1, 0.1]) coinDoor(kit, x);
  kit.light({ x: 0, z: 0.55, radius: 1.1, strength: 0.8, channel: 'screen' });
};

export default arcade;
