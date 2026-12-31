import { floorSize } from '../../floor/rooms';
import { between, randomOf, type Random } from '../../random';

export type Side = 'back' | 'left' | 'front' | 'right';

export interface House {
  x: number;
  z: number;
  width: number;
  depth: number;
  top: number;
  sides: readonly Side[]; // of the office
  // whether distance counts from the far end of the plot, along x and z
  turned: readonly [boolean, boolean];
}

// the floor and the lettering in front of it
export const plot = { width: floorSize.width, depth: floorSize.depth + 6.5 };

interface Block {
  away: number;
  width: number;
  depth: number;
  top: number;
}

// taller further away
function block(random: Random): Block {
  const away = 7 + random() ** 1.5 * 75;
  const width = between(random, 4, 11);
  const depth = between(random, 4, 11);
  const top = -9 + random() * 8 + away * 0.2 * random() ** 1.4;
  return { away, width, depth, top };
}

const many = <T>(count: number, make: () => T): T[] => Array.from({ length: count }, make);

// behind the floor and to its left
function quarter(key: string): House[] {
  const random = randomOf(key);
  const turned = [false, false] as const;
  return many(230, () => {
    const behind = random() < 0.58;
    const { away, width, depth, top } = block(random);
    return behind
      ? {
          x: between(random, -60, floorSize.width + 4),
          z: -away - depth / 2,
          width,
          depth,
          top,
          sides: ['back'],
          turned,
        }
      : {
          x: -away - width / 2,
          z: between(random, -30, floorSize.depth - 15),
          width,
          depth,
          top,
          sides: ['left'],
          turned,
        };
  });
}

// behind the floor and beyond its right end
function corner(key: string): House[] {
  const random = randomOf(key);
  return many(70, () => {
    const { away, width, depth, top } = block(random);
    const x = between(random, floorSize.width + 7, floorSize.width + 64);
    return {
      x,
      z: -away - depth / 2,
      width,
      depth,
      top,
      sides: ['back', 'right'],
      turned: [true, false],
    };
  });
}

// right of the floor, where neither a quarter nor a corner reaches
function flank(key: string): House[] {
  const random = randomOf(key);
  return many(45, () => {
    const { away, width, depth, top } = block(random);
    const x = floorSize.width + away + width / 2;
    const z = between(random, -7, 22);
    return { x, z, width, depth, top, sides: ['right'], turned: [true, false] };
  });
}

const facing: Record<Side, Side> = { back: 'front', front: 'back', left: 'right', right: 'left' };

// half a turn around the plot
const across = (house: House): House => ({
  ...house,
  x: plot.width - house.x,
  z: plot.depth - house.z,
  sides: house.sides.map((side) => facing[side]),
  turned: [!house.turned[0], !house.turned[1]],
});

// the first 230 are the picture from the usual angle
export const houses: readonly House[] = [
  ...quarter('city'),
  ...quarter('city across').map(across),
  ...corner('city corner'),
  ...corner('city corner across').map(across),
  ...flank('city flank'),
  // left and further front, out of the usual picture
  ...flank('city flank across')
    .map(across)
    .map((house): House => ({ ...house, sides: ['left', 'front'] })),
];
