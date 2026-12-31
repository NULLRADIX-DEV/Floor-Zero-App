import { CylinderGeometry } from 'three';
import { between, type Random } from '../../../random';
import type { Kit } from '../../kit';
import { books, leaf, mug } from '../../small';
import { surface } from './table';

function notepad(kit: Kit, random: Random): void {
  kit.small(0, 0, 0, 0.15, 0.008, 0.21, 0.86);
  for (let index = 0; index < 7; index += 1) {
    const z = -0.08 + index * 0.024;
    kit.line([-0.055, 0.0095, z], [between(random, 0.01, 0.055), 0.0095, z], 0, true);
  }
  kit.at({ x: 0.03, y: 0.013, pitch: Math.PI / 2, yaw: 0.5 }, () => {
    kit.add(new CylinderGeometry(0.004, 0.004, 0.14, 6), 0.15);
  });
}

function penCup(kit: Kit, random: Random): void {
  kit.cylinder(0, 0, 0, 0.032, 0.036, 0.09, 0.3, { sides: 12 });
  for (let index = 0; index < 5; index += 1) {
    const tone = between(random, 0.2, 0.9);
    const x = between(random, -0.015, 0.015);
    const z = between(random, -0.015, 0.015);
    const pitch = between(random, -0.25, 0.25);
    const roll = between(random, -0.25, 0.25);
    kit.at({ x, y: 0.1, z, pitch, roll }, () => {
      kit.add(new CylinderGeometry(0.0035, 0.0035, 0.15, 5), tone);
    });
  }
}

const pot = [
  [0, 0],
  [0.04, 0],
  [0.05, 0.06],
  [0.045, 0.06],
  [0, 0.05],
] as const;

function succulent(kit: Kit, random: Random): void {
  kit.turned(pot, 0, 0, 0, 0.7, { sides: 14 });
  for (let index = 0; index < 9; index += 1)
    kit.at({ y: 0.05, yaw: (index / 9) * Math.PI * 2, pitch: -0.7 }, () => {
      leaf(kit, 0.03, 0.09, between(random, 0.3, 0.55));
    });
}

function stickyNotes(kit: Kit, random: Random): void {
  for (let index = 0; index < 3; index += 1) {
    const tone = between(random, 0.7, 0.95);
    const y = 0.91 + between(random, -0.01, 0.01);
    const roll = between(random, -0.12, 0.12);
    kit.plane(0.24 - index * 0.06, y, 0.188, 0.05, 0.05, tone, { turn: [0, Math.PI, roll] });
  }
}

// what somebody who works here leaves lying around
export function things(kit: Kit, random: Random, width: number): void {
  const mugX = -0.52 + between(random, -0.03, 0.03);
  mug(kit, mugX, surface, -0.12, between(random, 0.3, 0.95));
  if (random() > 0.35) {
    const count = Math.floor(2 + random() * 3);
    books(kit, random, -width / 2 + 0.17, surface, 0.18, count, between(random, -0.3, 0.3));
  }
  if (random() > 0.4)
    kit.at({ x: 0.55, y: surface, z: -0.24, yaw: between(random, -0.4, 0.2) }, () =>
      notepad(kit, random),
    );
  if (random() > 0.5) kit.at({ x: -0.68, y: surface }, () => penCup(kit, random));
  if (random() > 0.55)
    kit.at({ x: 0.42, y: surface, z: 0.2, yaw: between(random, -0.3, 0.3) }, () =>
      succulent(kit, random),
    );
  // a picture frame
  if (random() > 0.5) kit.small(0.2, 0.745, 0.32, 0.1, 0.13, 0.01, 0.15, { turn: [0.2, 0, 0] });
  if (random() > 0.55) stickyNotes(kit, random);
}
