import { standardLook } from '../../src/office/figure/look';
import { local } from '../../src/office/floor/local';
import { seats } from '../../src/office/floor/seats';
import type { Seat, Spot } from '../../src/office/floor/shapes';
import { pauseSpots } from '../../src/office/floor/spots';
import { Body } from '../../src/office/sim/body';
import { posed } from './figurePoints';
import { frame } from './officeRun';

const coffee = pauseSpots.find((spot) => spot.id === 'coffee')!;

export const seatNamed = (id: string): Seat => seats.find((seat) => seat.id === id)!;

export const seatSpot = (seat: Seat): Spot => ({
  ...coffee,
  id: seat.id,
  x: seat.x,
  z: seat.z,
  yaw: seat.yaw,
  seat,
  pose: seat.chair ? 'type' : 'sofa',
});

const legs = ['Left', 'Right'] as const;
const along = [-0.074, 0, 0.079, 0.158]; // heel to toe under the shin

export interface Sole {
  x: number;
  y: number;
  z: number;
}

// the points of both soles and of both shins on the floor plan
export function legPoints(body: Body) {
  const point = posed(body.pose);
  const world = (bone: string, y: number, z: number): Sole => {
    const at = point(bone, 0, y, z);
    const on = local(body, at.x, at.z);
    return { x: on.x, y: at.y + body.y, z: on.z };
  };
  return {
    soles: legs.map((side) => along.map((ahead) => world(`foot${side}`, -0.082, ahead))),
    shins: legs.map((side) =>
      [0, -0.1, -0.2, -0.3, -0.42].map((down) => world(`shin${side}`, down, 0)),
    ),
  };
}

// somebody who sits down on the seat from beside it and gets up again, seen in every frame
export function sitAndRise(seat: Seat, see: (body: Body) => void): Body {
  const body = new Body('backend', standardLook('backend', 'backend'));
  const from = local(seat, seat.chair ? -1.3 : -1, seat.chair ? -1 : 1.2);
  const away: Spot = { ...coffee, id: 'away', ...from };
  let time = 0;
  const run = (seconds: number) => {
    for (let left = Math.round(seconds / frame); left > 0; left -= 1) {
      body.step((time += frame), frame, [body], null);
      see(body);
    }
  };
  body.aim(away, 'stand');
  body.settle(0);
  body.aim(seatSpot(seat), seatSpot(seat).pose);
  run(12);
  body.aim(away, 'stand');
  run(8);
  return body;
}
