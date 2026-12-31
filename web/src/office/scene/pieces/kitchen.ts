import type { PieceBuilder } from '../kit';
import { coffeeMachine } from '../parts/kitchen/coffeeMachine';
import { counter, worktop } from '../parts/kitchen/counter';
import { fridge } from '../parts/kitchen/fridge';
import { fruit } from '../parts/kitchen/fruit';
import { grinder } from '../parts/kitchen/grinder';
import { hob } from '../parts/kitchen/hob';
import { kettle } from '../parts/kitchen/kettle';
import { shelves } from '../parts/kitchen/shelves';
import { sink } from '../parts/kitchen/sink';
import { toaster } from '../parts/kitchen/toaster';

const kitchen: PieceBuilder<'kitchen'> = (kit, _, random) => {
  counter(kit);
  kit.at({ x: 1.2, y: worktop }, () => sink(kit));
  kit.at({ x: 2.7, y: worktop }, () => hob(kit));
  kit.at({ x: 4.1, y: worktop, z: -0.02 }, () => coffeeMachine(kit, random));
  kit.at({ x: 3.45, y: worktop, z: -0.05, yaw: 0.5 }, () => kettle(kit));
  kit.at({ x: 4.62, y: worktop, z: -0.08 }, () => grinder(kit, random));
  kit.at({ x: 5.1, y: worktop, yaw: -0.1 }, () => toaster(kit));
  kit.at({ x: 5.75, y: worktop, z: 0.05 }, () => fruit(kit, random));
  shelves(kit, random);
  kit.at({ x: 7.8, z: 0.02 }, () => fridge(kit, random));
};

export default kitchen;
