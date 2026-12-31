import {
  BufferAttribute,
  BufferGeometry,
  DynamicDrawUsage,
  Points,
  ShaderMaterial,
  Vector3,
} from 'three';
import { pace } from '../../../motion/pace';
import { pull, settle, type Spring } from '../../../motion/spring';
import { randomOf } from '../../random';
import type { Figure } from '../../sim/shapes';
import type { Frame } from '../../views/view';
import { rampChunk } from '../ramp';
import { uniformsOf, type Shared } from '../shared';
import { createBursts } from './bursts';
import { noiseChunk } from './chunks';
import { free, type Effect } from './effect';

// streams under way at once, further messages join one or wait
const flights = 80;
const perMessage = 130;
const capacity = flights * perMessage;
const busyFrom = 6; // more messages than this in the window and one stream a receiver is enough
const head = { standing: 1.56, seated: 1.18 };
const never = -99;

interface Flight {
  from: string;
  to: string;
  start: number;
  seconds: number;
  tail: Vector3;
  front: Vector3;
  ends: number; // when its ring has gone, endless until it has landed
}

// where the middle of a drawn head is, false for somebody without a body
export type Heads = (id: string, out: Vector3) => boolean;

const vertexShader = /* glsl */ `
attribute vec3 b;
attribute vec3 q;
uniform float uClock;
uniform float uPixels;
uniform float uRatio;
uniform float uShown;
varying float vBright;
${noiseChunk}
float chance(float n) {
  return noise(n * 91.7);
}
void main() {
  float k = (uClock - q.x) / q.y;
  float e = k * k * (3. - 2. * k);
  vec3 p = mix(position, b, e);
  float arc = sin(clamp(k, 0., 1.) * 3.14159);
  p.y += arc * (1.1 + distance(position, b) * .09);
  // 1 leads the message, the others trail behind it
  float lead = 1. - floor(q.z) / ${perMessage}.;
  float head = lead * lead * lead;
  p += (vec3(chance(q.z), chance(q.z + 3.), chance(q.z + 7.)) - .5) * (1. - head) * (.04 + .2 * arc);
  float ends = smoothstep(0., .08, k) * smoothstep(1., .92, k);
  vBright = ends * (.5 + .5 * lead) * uShown;
  vec4 seen = modelViewMatrix * vec4(p, 1.);
  gl_Position = projectionMatrix * seen;
  gl_PointSize = max((3.5 + 4. * head) * uRatio, uPixels * (.045 + .07 * head) / -seen.z);
  if (vBright <= 0.) gl_Position = vec4(2., 2., 2., 1.);
}`;

// ink over the picture: where streams cross nothing gets brighter than near
const fragmentShader = /* glsl */ `
varying float vBright;
${rampChunk}
void main() {
  float cover = smoothstep(.5, .25, length(gl_PointCoord - .5)) * vBright;
  gl_FragColor = vec4(onRamp(nearLevel) * cover, cover);
}`;

const headByNumbers = (figure: Figure, out: Vector3) =>
  out.set(
    figure.x,
    figure.y + head.standing + (head.seated - head.standing) * figure.seated,
    figure.z,
  );

export function createStreams(shared: Shared): Effect & {
  send(from: string, to: string): void;
  aim(heads: Heads): void;
  show(on: boolean): void;
  landed(): readonly string[];
} {
  const attribute = () =>
    new BufferAttribute(new Float32Array(capacity * 3), 3).setUsage(DynamicDrawUsage);
  const tails = attribute();
  const fronts = attribute();
  const timing = attribute();
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', tails);
  geometry.setAttribute('b', fronts);
  geometry.setAttribute('q', timing);
  const uniforms = {
    ...uniformsOf(shared),
    uClock: { value: 0 },
    uRatio: { value: 1 },
    uShown: { value: 1 },
  };
  const points = new Points(
    geometry,
    new ShaderMaterial({
      uniforms,
      transparent: true,
      depthWrite: false,
      premultipliedAlpha: true,
      vertexShader,
      fragmentShader,
    }),
  );
  points.frustumCulled = false;
  points.renderOrder = 6;
  const bursts = createBursts(uniforms, flights);
  points.add(bursts.object);

  const random = randomOf('streams');
  const slots = new Array<Flight | null>(flights).fill(null);
  const shown: Spring = { value: 1, speed: 0 };
  let pending: (readonly [string, string])[] = [];
  let recent: number[] = [];
  let reached: string[] = []; // in this step
  let heads: Heads = () => false;
  let flying = 0;
  let origin = 0; // the shader counts from here, small numbers stay exact
  let wanted = true;

  const endOf = (figure: Figure, out: Vector3) =>
    heads(figure.id, out) ? out : headByNumbers(figure, out);

  function clear(): void {
    for (let index = 0; index < capacity; index += 1) timing.setXYZ(index, never, 1, 0);
    timing.needsUpdate = true;
    slots.fill(null);
    bursts.clear();
    flying = 0;
    recent = [];
  }

  // false when there is no room yet, the message waits
  function launch({ company, time }: Frame, from: string, to: string): boolean {
    const sender = company.figure(from);
    const receiver = company.figure(to);
    if (!sender || !receiver) return true;
    recent = recent.filter((at) => time - at < pace.streamWindow);
    const slot = slots.indexOf(null);
    const busy = recent.length >= busyFrom || slot < 0;
    // it goes with the one that is on its way to the same person
    if (busy && slots.some((one) => one?.to === to && one.ends === Infinity)) {
      recent.push(time);
      return true;
    }
    if (slot < 0) return false;
    recent.push(time);
    const tail = endOf(sender, new Vector3());
    const front = endOf(receiver, new Vector3());
    const seconds = pace.streamFlight + tail.distanceTo(front) * pace.streamPerMetre;
    slots[slot] = { from, to, start: time, seconds, tail, front, ends: Infinity };
    flying += 1;
    for (let index = 0; index < perMessage; index += 1) {
      const leaves = time - origin + (index / perMessage) * pace.streamLength;
      timing.setXYZ(slot * perMessage + index, leaves, seconds, index + random());
    }
    timing.needsUpdate = true;
    return true;
  }

  function land(time: number): void {
    slots.forEach((one, slot) => {
      if (!one) return;
      if (one.ends === Infinity && time >= one.start + one.seconds) {
        one.ends = time + pace.streamLength;
        reached.push(one.to);
        bursts.add(slot, one.front, time - origin);
      }
      if (time < one.ends) return;
      slots[slot] = null;
      flying -= 1;
    });
  }

  // both ends stay with their people
  function follow({ company }: Frame): void {
    if (!flying) return;
    slots.forEach((one, slot) => {
      if (!one) return;
      const sender = company.figure(one.from);
      const receiver = company.figure(one.to);
      if (sender) endOf(sender, one.tail);
      if (receiver) endOf(receiver, one.front);
      for (let index = slot * perMessage; index < (slot + 1) * perMessage; index += 1) {
        tails.setXYZ(index, one.tail.x, one.tail.y, one.tail.z);
        fronts.setXYZ(index, one.front.x, one.front.y, one.front.z);
      }
    });
    tails.needsUpdate = true;
    fronts.needsUpdate = true;
    bursts.follow();
  }

  clear();
  return {
    object: points,
    send(from, to) {
      if (wanted) pending.push([from, to]);
    },
    aim(locate) {
      heads = locate;
    },
    show(on) {
      wanted = on;
    },
    step(frame) {
      if (frame.motion) pull(shown, wanted ? 1 : 0, pace.lightRate, frame.seconds);
      else settle(shown, wanted ? 1 : 0);
      const gone = !frame.motion || (!wanted && shown.value < 0.01);
      reached = [];
      if (!gone) land(frame.time);
      if (gone) {
        if (flying) clear();
        pending = [];
      } else if (pending.length) {
        if (!flying) {
          clear();
          origin = frame.time;
        }
        pending = pending.filter(([from, to]) => !launch(frame, from, to));
      }
      follow(frame);
      uniforms.uRatio.value = frame.ratio;
      uniforms.uClock.value = frame.time - origin;
      uniforms.uShown.value = shown.value;
      points.visible = !gone;
    },
    landed: () => reached,
    destroy: () => free(points),
  };
}
