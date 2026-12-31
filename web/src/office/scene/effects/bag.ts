import type { Object3D } from 'three';
import { pace } from '../../../motion/pace';
import { countAt, type Effect } from './effect';

const contact = 0.1; // share of a punch the bag answers late
const push = 0.2; // radians the bag would hang at under a steady punch
const damping = 0.2;
const rest = 1e-4;

const jab = (time: number) =>
  Math.max(0, Math.sin(((time * pace.punch + 1 - contact) % 1) * Math.PI)) ** 5;

// a damped pendulum, exact for a push that holds during the step
export function createBag(bag: Object3D): Effect {
  let angle = 0;
  let speed = 0;
  const swing = pace.bagSwing;
  const wave = swing * Math.sqrt(1 - damping * damping);
  return {
    object: bag,
    step({ company, motion, time, seconds }) {
      const boxing = countAt(company, 'box') > 0;
      const goal = boxing ? push * jab(time) : 0;
      const offset = angle - goal;
      const drift = (speed + damping * swing * offset) / wave;
      const decay = Math.exp(-damping * swing * seconds);
      const cos = Math.cos(wave * seconds);
      const sin = Math.sin(wave * seconds);
      angle = goal + decay * (offset * cos + drift * sin);
      speed =
        decay * (speed * cos - ((damping * swing * speed + swing * swing * offset) / wave) * sin);
      if (!motion || (!boxing && Math.abs(angle) < rest && Math.abs(speed) < rest))
        angle = speed = 0;
      bag.rotation.x = angle;
    },
    // the bag itself belongs to the scene
    destroy: () => {
      bag.rotation.x = 0;
    },
  };
}
