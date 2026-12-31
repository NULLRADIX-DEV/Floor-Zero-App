import type { PieceBuilder, Kit } from '../kit';
import type { ScreenKind } from '../../floor/shapes';
import { keyboard } from '../parts/desk/keyboard';
import { lamp } from '../parts/desk/lamp';
import { monitor } from '../parts/desk/monitor';
import { drawers, tower } from '../parts/desk/storage';
import { divider, surface, table } from '../parts/desk/table';
import { things } from '../parts/desk/things';

const single = [{ x: 0, z: 0.2, yaw: 0, width: 0.66, height: 0.39 }];
const pair = [
  { x: 0.3, z: 0.2, yaw: 0.22, width: 0.66, height: 0.39 },
  { x: -0.38, z: 0.17, yaw: -0.3, width: 0.6, height: 0.36 },
];

function monitors(kit: Kit, screens: readonly ScreenKind[], owner: string): void {
  const places = screens.length === 2 ? pair : single;
  places.forEach(({ x, z, yaw, width, height }, index) => {
    monitor(kit, { x, y: surface, z, yaw }, { width, height, screen: screens[index]!, owner });
  });
}

function mouse(kit: Kit): void {
  const shape = { finish: 'gloss', stretch: [0.8, 0.55, 1.3] } as const;
  kit.ball(-0.27, 0.757, -0.19, 0.03, 0.7, shape);
  kit.tube(
    [
      [-0.27, 0.76, -0.15],
      [-0.25, 0.748, -0.04],
      [-0.15, 0.747, 0.1],
    ],
    0.0025,
    0.15,
    { sides: 4 },
  );
}

const desk: PieceBuilder<'desk'> = (kit, piece, random) => {
  const { id, width, screens, used } = piece;
  table(kit, width);
  kit.at({ x: width / 2 - 0.32, z: 0.08 }, () => drawers(kit));
  kit.at({ x: -width / 2 + 0.3, z: 0.12 }, () => tower(kit));
  monitors(kit, screens, id);
  kit.small(-0.04, surface, -0.19, 0.72, 0.003, 0.28, 0.1, { edge: 0.16 }); // mat
  kit.at({ x: 0.06, y: 0.746, z: -0.2 }, () => keyboard(kit, random));
  mouse(kit);
  kit.at({ x: width / 2 - 0.14, y: surface, z: 0.22, yaw: 2.35 }, () => lamp(kit, id));
  kit.light({ x: 0, z: -0.32, radius: 0.75, strength: 0.75, channel: 'screen', owner: id });
  if (used) things(kit, random, width);
  if (piece.divider) divider(kit, width);
};

export default desk;
