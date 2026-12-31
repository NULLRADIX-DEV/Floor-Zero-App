import { local } from './local';
import { roomOf } from './rooms';
import type { Point, Room, ScreenKind } from './shapes';

export type Area = Pick<Room, 'left' | 'back' | 'right' | 'front'>;
export type Gap = readonly [from: number, to: number];
export type Leaf = 'blades' | 'split' | 'tree';

type Of<Kind extends string, Extra = unknown> = {
  kind: Kind;
  x: number;
  z: number;
  yaw: number;
} & Extra;

export type Piece =
  | Of<
      'desk',
      {
        id: string;
        width: number;
        screens: readonly ScreenKind[];
        divider: boolean;
        tone: number;
        used: boolean;
      }
    >
  | Of<'chair', { id: string; tone: number }>
  | Of<'shelf', { width: number; height: number; rows: number; full: boolean }>
  // a leaf by chance costs the builder one random number
  | Of<'plant', { size: number; leaf: Leaf; leafByChance: boolean }>
  | Of<'wall', { length: number; gaps: readonly Gap[]; low: boolean }>
  | Of<'facade', { length: number }>
  | Of<'slab'>
  | Of<'tube', { length: number; strength: number; clip: Area }>
  | Of<'pendant', { height: number; radius: number; strength: number; reach: number; clip: Area }>
  | Of<'planningTable'>
  | Of<'planBoard', { clip: Area }>
  | Of<'numberBoard'>
  | Of<'phoneBooth'>
  | Of<'taskWall'>
  | Of<'printer'>
  | Of<'deviceShelf'>
  | Of<'lockers'>
  | Of<'softbox', { clip: Area }>
  | Of<'camera'>
  | Of<'speaker'>
  | Of<'bench'>
  | Of<'waterCooler'>
  // hangs with its origin at this height
  | Of<'bag', { height: number }>
  | Of<'sofa', { width: number; tone: number }>
  | Of<'armchair'>
  // lean: where the upper cushion sits
  | Of<'beanbag', { size: 'small' | 'large'; tone: number; lean: Point }>
  | Of<
      'roundTable',
      { radius: number; height: number; tone: number; things: 'none' | 'lounge' | 'meeting' }
    >
  | Of<'stool', { tone: number }>
  | Of<'kitchen'>
  | Of<'island'>
  | Of<'television'>
  | Of<'pingPong'>
  | Of<'arcade'>
  | Of<'bagFrame'>
  | Of<'radio'>
  | Of<'floorLamp'>
  | Of<'rack'>
  | Of<'serverTray'>
  | Of<'ladder'>
  | Of<'memoryTree'>;

export type PieceKind = Piece['kind'];

const back = Math.PI;
const left = -Math.PI / 2;
const right = Math.PI / 2;

interface DeskSetup {
  yaw?: number;
  width?: number;
  divider?: boolean;
  tone: number;
  used?: boolean;
}

// a desk and the chair in front of it, pushed aside when nobody sits there
function workplace(
  id: string,
  x: number,
  z: number,
  screens: readonly ScreenKind[],
  { yaw = 0, width = 1.7, divider = false, tone, used = true }: DeskSetup,
): Piece[] {
  const [aside, behind, turn] = used ? [0, -0.66, 0] : [0.1, -0.5, 0.5];
  return [
    { kind: 'desk', id, x, z, yaw, width, screens, divider, tone, used },
    { kind: 'chair', id, ...local({ x, z, yaw }, aside, behind), yaw: yaw + turn, tone },
  ];
}

function wall(
  [x, z]: readonly [number, number],
  [toX, toZ]: readonly [number, number],
  gaps: readonly Gap[] = [],
  low = false,
): Piece {
  const length = Math.hypot(toX - x, toZ - z);
  return { kind: 'wall', x, z, yaw: Math.atan2(z - toZ, toX - x), length, gaps, low };
}

const lowWall = (from: [number, number], to: [number, number], gaps: readonly Gap[] = []) =>
  wall(from, to, gaps, true);

const plant = (x: number, z: number, size: number, leaf: Leaf, leafByChance = false): Piece => ({
  kind: 'plant',
  x,
  z,
  yaw: 0,
  size,
  leaf,
  leafByChance,
});

function shelf(
  x: number,
  z: number,
  yaw: number,
  width: number,
  height: number,
  rows: number,
  full = false,
): Piece {
  return { kind: 'shelf', x, z, yaw, width, height, rows, full };
}

function tube(x: number, z: number, length: number, strength: number, clip: Area, yaw = 0): Piece {
  return { kind: 'tube', x, z, yaw, length, strength, clip };
}

function pendant(
  [x, z]: readonly [number, number],
  height: number,
  radius: number,
  strength: number,
  reach: number,
  clip: Area,
): Piece {
  return { kind: 'pendant', x, z, yaw: 0, height, radius, strength, reach, clip };
}

const ceo = roomOf('ceo');
const plan = roomOf('plan');
const lead = roomOf('lead');
const archive = roomOf('archive');
const server = roomOf('server');
const dev = roomOf('dev');
const quality = roomOf('quality');
const media = roomOf('media');
const business = roomOf('business');
const pause = roomOf('pause');
const northCorridor: Area = { left: 0, back: 7, right: 34, front: 9 };
const middleCorridor: Area = { left: 15, back: 9, right: 17, front: 22.4 };

const house: readonly Piece[] = [
  { kind: 'facade', x: 0, z: 0, yaw: 0, length: 34 },
  { kind: 'facade', x: 0, z: 30, yaw: right, length: 30 },
  { kind: 'slab', x: 0, z: 0, yaw: 0 },
  wall(
    [0, 7],
    [14, 7],
    [
      [4.6, 5.7],
      [11.9, 13],
    ],
  ),
  wall([14, 7], [22, 7], [[6.2, 7.3]]),
  wall([22, 7], [28.5, 7], [[4.6, 5.7]]),
  wall([28.5, 7], [34, 7], [[2.2, 3.3]]),
  wall([7, 0.02], [7, 6.95]),
  wall([14, 0.02], [14, 6.95]),
  wall([22, 0.02], [22, 6.95]),
  wall([28.5, 0.02], [28.5, 6.95]),
  lowWall([0, 9], [15, 9], [[12.6, 14]]),
  lowWall([15, 9], [15, 22.4], [[6, 8]]),
  lowWall([17, 9], [34, 9]),
  lowWall([17, 9], [17, 13.45], [[1.7, 2.9]]),
  lowWall([17, 13.4], [17, 17.85], [[1.7, 2.9]]),
  lowWall([17, 17.9], [17, 22.35], [[1.7, 2.9]]),
  lowWall([17, 13.4], [34, 13.4]),
  lowWall([17, 17.9], [34, 17.9]),
  lowWall([17, 22.4], [34, 22.4]),
  lowWall([0, 22.4], [15, 22.4], [[8.4, 9.8]]),
  lowWall([11, 22.5], [11, 30], [[5.2, 6.6]]),
];

const ceoRoom: readonly Piece[] = [
  ...workplace('ceo', 3.6, 2.9, ['model', 'editor'], { width: 2.2, tone: 0.14 }),
  { kind: 'armchair', x: 2.85, z: 4.95, yaw: back - 0.25 },
  { kind: 'armchair', x: 4.35, z: 4.95, yaw: back + 0.25 },
  shelf(0.3, 4.6, right, 2.6, 2.1, 5),
  plant(0.7, 0.8, 1.5, 'blades'),
  plant(6.3, 0.8, 1.35, 'split'),
  plant(6.4, 6.2, 0.9, 'tree'),
  { kind: 'sofa', x: 6.4, z: 3.4, yaw: left, width: 1.7, tone: 0.2 },
  pendant([3.6, 3.1], 2.5, 0.34, 0.95, 3.3, ceo),
];

const planningChairs: readonly Piece[] = Array.from({ length: 6 }, (_, i) => {
  const front = i % 2 === 1;
  const x = 9.45 + Math.floor(i / 2) * 1.05;
  const z = front ? 4.75 : 2.85;
  return { kind: 'chair', id: `planning-${i + 1}`, x, z, yaw: front ? back : 0, tone: 0.22 };
});

const planningRoom: readonly Piece[] = [
  { kind: 'planningTable', x: 10.5, z: 3.8, yaw: 0 },
  ...planningChairs,
  { kind: 'planBoard', x: 10.5, z: 0.3, yaw: 0, clip: plan },
  pendant([9.8, 3.8], 2.1, 0.26, 0.8, 2.7, plan),
  pendant([11.2, 3.8], 2.1, 0.26, 0.8, 2.7, plan),
  plant(7.6, 6.2, 1.15, 'blades', true),
  plant(13.4, 0.7, 1.2, 'split'),
];

const leadRoom: readonly Piece[] = [
  ...workplace('cto', 18, 2.2, ['editor', 'editor'], { width: 1.95, tone: 0.1 }),
  ...workplace('lead-2', 15.8, 4.9, ['numbers'], { tone: 0.2 }),
  ...workplace('lead-3', 18, 5.1, ['drawing'], { tone: 0.3 }),
  ...workplace('lead-4', 20.3, 4.9, ['numbers'], { tone: 0.15 }),
  plant(14.6, 0.8, 1.4, 'tree', true),
  plant(21.4, 0.8, 1.2, 'blades', true),
  shelf(15.9, 0.42, 0, 1.6, 1.3, 3),
  shelf(20.1, 0.42, 0, 1.6, 1.3, 3),
  tube(18, 2.2, 2.2, 0.8, lead),
  tube(18, 5, 4.8, 0.72, lead),
];

const archiveRoom: readonly Piece[] = [
  { kind: 'memoryTree', x: 24.4, z: 3.7, yaw: 0 },
  shelf(23.2, 0.42, 0, 1.95, 2.35, 6, true),
  shelf(25.25, 0.42, 0, 1.95, 2.35, 6, true),
  shelf(27.3, 0.42, 0, 1.95, 2.35, 6, true),
  shelf(28.2, 2.9, left, 2.7, 2.35, 6, true),
  shelf(22.3, 2.4, right, 2.6, 2.35, 6, true),
  { kind: 'ladder', x: 26.1, z: 0.82, yaw: 0 },
  ...workplace('archive-1', 27, 5.2, ['document'], { tone: 0.25 }),
  tube(25.2, 1.2, 4, 0.6, archive),
];

const rack = (x: number, z: number): Piece => ({ kind: 'rack', x, z, yaw: 0 });

const serverRoom: readonly Piece[] = [
  ...[29.4, 30.06, 30.72, 31.38, 32.04, 32.7, 33.36].map((x) => rack(x, 1.4)),
  ...[30.7, 31.36, 32.02, 32.68, 33.34].map((x) => rack(x, 4.6)),
  { kind: 'serverTray', x: 31.4, z: 1.4, yaw: 0 },
  tube(31.4, 2.9, 3.6, 0.55, server),
  tube(31.6, 5.9, 3, 0.42, server),
];

const beanbag = (x: number, z: number, tone: number, leanX: number, leanZ: number): Piece => ({
  kind: 'beanbag',
  x,
  z,
  yaw: 0,
  size: 'small',
  tone,
  lean: { x: leanX, z: leanZ },
});

const development: readonly Piece[] = [
  ...workplace('allrounder', 2.4, 12.1, ['editor', 'website'], { divider: true, tone: 0.25 }),
  ...workplace('dev-2', 4.35, 12.1, ['numbers'], { divider: true, tone: 0.1 }),
  ...workplace('backend', 6.3, 12.1, ['editor', 'terminal'], { divider: true, tone: 0.2 }),
  ...workplace('dev-4', 8.25, 12.1, ['document'], { divider: true, tone: 0.3 }),
  ...workplace('devops', 2.4, 12.95, ['terminal'], { yaw: back, tone: 0.15 }),
  ...workplace('frontend', 4.35, 12.95, ['website', 'editor'], { yaw: back, tone: 0.25 }),
  ...workplace('dev-7', 6.3, 12.95, ['drawing'], { yaw: back, tone: 0.1 }),
  ...workplace('dev-8', 8.25, 12.95, ['website'], { yaw: back, tone: 0.2 }),
  ...workplace('dev-9', 2.4, 18, ['model'], { divider: true, tone: 0.3 }),
  ...workplace('dev-10', 4.35, 18, ['terminal', 'editor'], { divider: true, tone: 0.15 }),
  ...workplace('dev-11', 2.4, 18.85, ['editor'], { yaw: back, tone: 0.1, used: false }),
  ...workplace('dev-12', 4.35, 18.85, ['editor'], { yaw: back, tone: 0.1, used: false }),
  ...workplace('dev-manager', 12.4, 12.2, ['numbers'], { tone: 0.1 }),
  tube(5.3, 12.5, 6.6, 0.92, dev),
  tube(3.4, 18.4, 3, 0.85, dev),
  tube(12.4, 12.2, 1.8, 0.72, dev),
  pendant([11.6, 17.6], 2, 0.36, 0.85, 2.9, dev),
  {
    kind: 'roundTable',
    x: 11.6,
    z: 17.6,
    yaw: 0,
    radius: 0.5,
    height: 0.42,
    tone: 0.5,
    things: 'none',
  },
  beanbag(10.45, 17.8, 0.3, -0.138, 0.024),
  beanbag(12.7, 17.25, 0.45, 0.132, -0.042),
  beanbag(11.9, 18.8, 0.2, 0.036, 0.144),
  shelf(12.6, 22.1, back, 2.4, 1.25, 3),
  { kind: 'printer', x: 6.2, z: 21.9, yaw: back },
  { kind: 'phoneBooth', x: 8.7, z: 18.4, yaw: 0 },
  { kind: 'taskWall', x: 7.4, z: 9.55, yaw: 0 },
  plant(0.7, 9.7, 1.4, 'split'),
  plant(14.3, 21.7, 1.5, 'blades'),
  plant(0.7, 21.6, 1.3, 'tree'),
  plant(10.4, 9.7, 1.1, 'blades'),
  plant(0.6, 15.5, 1.2, 'split'),
];

const meetingChairs: readonly Piece[] = [0, 2.1, 4.2].map((angle, i) => {
  const x = 30.8 + Math.sin(angle) * 0.85;
  const z = 20 + Math.cos(angle) * 0.85;
  return { kind: 'chair', id: `meeting-${i + 1}`, x, z, yaw: angle + back, tone: 0.3 };
});

const eastRooms: readonly Piece[] = [
  ...workplace('quality-1', 19.6, 11.4, ['numbers'], { tone: 0.2 }),
  ...workplace('tester', 22.25, 11.4, ['website'], { tone: 0.25 }),
  ...workplace('logic-reviewer', 24.9, 11.4, ['editor'], { tone: 0.1 }),
  ...workplace('quality-4', 27.55, 11.4, ['document'], { tone: 0.2 }),
  ...workplace('quality-5', 30.2, 11.4, ['numbers'], { tone: 0.3 }),
  tube(24.9, 11.3, 11.8, 0.84, quality),
  ...workplace('media-1', 19.6, 15.8, ['numbers'], { tone: 0.3 }),
  ...workplace('media-2', 22.25, 15.8, ['drawing'], { tone: 0.15 }),
  ...workplace('media-3', 24.9, 15.8, ['model', 'model'], { tone: 0.25 }),
  ...workplace('media-4', 27.55, 15.8, ['film', 'film'], { tone: 0.1 }),
  ...workplace('media-5', 30.2, 15.8, ['film'], { tone: 0.2 }),
  tube(24.9, 15.7, 11.8, 0.84, media),
  ...workplace('business-1', 19.6, 20.2, ['numbers'], { tone: 0.15 }),
  ...workplace('business-2', 22.35, 20.2, ['document'], { tone: 0.3 }),
  ...workplace('business-3', 25.1, 20.2, ['drawing'], { tone: 0.15 }),
  ...workplace('business-4', 27.85, 20.2, ['document'], { tone: 0.25 }),
  tube(23.725, 20.1, 9.45, 0.84, business),
  { kind: 'deviceShelf', x: 32.4, z: 9.4, yaw: 0 },
  shelf(33.55, 11.9, left, 2, 1.25, 3),
  shelf(33.55, 16.9, left, 1.6, 1.25, 3),
  { kind: 'lockers', x: 33.5, z: 20.2, yaw: left },
  { kind: 'softbox', x: 32.7, z: 14.4, yaw: -0.6, clip: media },
  { kind: 'camera', x: 31.9, z: 17.2, yaw: 2.6 },
  { kind: 'speaker', x: 28.9, z: 13.75, yaw: 0 },
  { kind: 'speaker', x: 31.5, z: 13.75, yaw: 0 },
  {
    kind: 'roundTable',
    x: 30.8,
    z: 20,
    yaw: 0,
    radius: 0.55,
    height: 0.74,
    tone: 0.5,
    things: 'meeting',
  },
  ...meetingChairs,
  plant(17.7, 13.95, 0.95, 'tree', true),
  plant(17.7, 18.5, 1.05, 'split'),
  plant(17.7, 9.6, 1.05, 'tree'),
];

const freelanceDesk = (n: number, x: number, z: number): Piece[] =>
  workplace(`freelance-${n}`, x, z, ['editor'], { tone: 0.1, used: false });

const freelanceRoom: readonly Piece[] = [
  ...freelanceDesk(1, 2.2, 24.9),
  ...freelanceDesk(2, 5.2, 24.9),
  ...freelanceDesk(3, 8.2, 24.9),
  ...freelanceDesk(4, 2.2, 28.2),
  ...freelanceDesk(5, 5.2, 28.2),
  ...freelanceDesk(6, 8.2, 28.2),
  plant(0.7, 29.2, 1.1, 'split', true),
  plant(10.3, 23, 1, 'tree', true),
];

const stool = (x: number, tone: number): Piece => ({ kind: 'stool', x, z: 26.1, yaw: 0, tone });

const pauseRoom: readonly Piece[] = [
  { kind: 'kitchen', x: 11.35, z: 22.86, yaw: 0 },
  { kind: 'island', x: 15.2, z: 25.3, yaw: 0 },
  stool(14, 0.55),
  stool(14.8, 0.3),
  stool(15.6, 0.55),
  stool(16.4, 0.3),
  pendant([14.1, 25.35], 1.95, 0.19, 0.62, 2.1, pause),
  pendant([15.2, 25.35], 1.95, 0.19, 0.62, 2.1, pause),
  pendant([16.3, 25.35], 1.95, 0.19, 0.62, 2.1, pause),
  { kind: 'sofa', x: 27.6, z: 29.1, yaw: back, width: 3, tone: 0.36 },
  { kind: 'sofa', x: 25, z: 27.4, yaw: right, width: 1.55, tone: 0.24 },
  {
    kind: 'roundTable',
    x: 27.5,
    z: 27.5,
    yaw: 0,
    radius: 0.58,
    height: 0.4,
    tone: 0.5,
    things: 'lounge',
  },
  { kind: 'television', x: 30.6, z: 27.4, yaw: left },
  { kind: 'pingPong', x: 19.9, z: 27.1, yaw: 0 },
  tube(19.9, 27.1, 2.4, 0.85, pause),
  { kind: 'arcade', x: 33.4, z: 24.2, yaw: left },
  { kind: 'arcade', x: 33.4, z: 25.2, yaw: left },
  { kind: 'bagFrame', x: 23.4, z: 24, yaw: 0 },
  shelf(28, 22.8, 0, 2.6, 1.5, 4),
  { kind: 'beanbag', x: 31.4, z: 23.2, yaw: 0, size: 'large', tone: 0.3, lean: { x: 0, z: -0.16 } },
  { kind: 'floorLamp', x: 29.7, z: 29.3, yaw: 0 },
  plant(24.2, 29.3, 1.3, 'blades', true),
  plant(32.6, 29.2, 1.45, 'tree', true),
  plant(11.6, 29.3, 1.4, 'split', true),
  plant(22.2, 22.9, 1.1, 'split', true),
  plant(17.2, 29.4, 1, 'split', true),
  { kind: 'radio', x: 25.4, z: 22.95, yaw: 0 },
];

const corridors: readonly Piece[] = [
  { kind: 'numberBoard', x: 17.6, z: 7.35, yaw: 0 },
  { kind: 'bench', x: 9.4, z: 7.45, yaw: 0 },
  { kind: 'waterCooler', x: 24.6, z: 7.35, yaw: 0 },
  plant(0.8, 8.4, 1.15, 'tree', true),
  plant(33.2, 8.3, 1.15, 'split', true),
  plant(15.6, 9.7, 1.15, 'tree', true),
  plant(16.5, 21.9, 1.15, 'split', true),
  ...[3.6, 10.4, 17.2, 24, 30.8].map((x) => tube(x, 8, 2.4, 0.5, northCorridor)),
  ...[12, 16, 20].map((z) => tube(16, z, 1.8, 0.5, middleCorridor, right)),
  { kind: 'bag', x: 23.4, z: 24, yaw: 0, height: 1.98 },
];

export const pieces: readonly Piece[] = [
  ...house,
  ...ceoRoom,
  ...planningRoom,
  ...leadRoom,
  ...archiveRoom,
  ...serverRoom,
  ...development,
  ...eastRooms,
  ...freelanceRoom,
  ...pauseRoom,
  ...corridors,
];
