import { Color, Mesh, MeshBasicMaterial, SphereGeometry } from 'three';
import { pace } from '../../../motion/pace';
import { pull, settle, type Spring } from '../../../motion/spring';
import { pauseSpots } from '../../floor/spots';
import { countAt, free, type Effect } from './effect';

export const reachOfArm = 0.52; // metres from a player to the bat
const handAside = 0.21; // the right hand is beside the player
const bounceAt = 0.68; // share of the way where the ball hits the table
const wander = 0.05;

const [left, right] = pauseSpots.filter((spot) => spot.pose === 'pingPong');
const middle = (left!.x + right!.x) / 2;
const half = (right!.x - left!.x) / 2 - reachOfArm;

// the left player hits at even turns of the swing, the right one at odd turns
const acrossAt = (hit: number) =>
  left!.z + (hit % 2 ? -handAside : handAside) + Math.sin(hit * 2.1) * wander;

function place(ball: Mesh, time: number): void {
  const turns = (time * pace.pingPong) / Math.PI;
  const hit = Math.floor(turns);
  const way = turns - hit;
  const along = (way * 2 - 1) * (hit % 2 ? -1 : 1);
  const arc = way < bounceAt ? way / bounceAt / 2 + 0.5 : (way - bounceAt) / (1 - bounceAt) / 2;
  ball.position.set(
    middle + along * half,
    0.8 + Math.sin(arc * Math.PI) * 0.28,
    acrossAt(hit) * (1 - way) + acrossAt(hit + 1) * way,
  );
}

export function createBall(): Effect {
  const ball = new Mesh(
    new SphereGeometry(0.022, 12, 8),
    new MeshBasicMaterial({ color: new Color(1, 1, 1) }),
  );
  const shown: Spring = { value: 0, speed: 0 };
  let first = true;
  return {
    object: ball,
    step({ company, motion, time, seconds }) {
      const goal = motion && countAt(company, 'pingPong') === 2 ? 1 : 0;
      if (first || !motion) settle(shown, goal);
      else pull(shown, goal, pace.lightRate, seconds);
      first = false;
      ball.visible = shown.value > 0.01;
      ball.scale.setScalar(shown.value);
      if (ball.visible) place(ball, time);
    },
    destroy: () => free(ball),
  };
}
