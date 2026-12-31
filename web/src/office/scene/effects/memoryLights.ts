import { BufferAttribute, BufferGeometry, Points, ShaderMaterial } from 'three';
import { pace } from '../../../motion/pace';
import { pull, settle, type Spring } from '../../../motion/spring';
import { between, randomOf } from '../../random';
import { inkChunk } from '../ramp';
import { uniformsOf, type Shared } from '../shared';
import { free, type Effect } from './effect';

const perTip = 5;
const spread = 0.1;
const flare = 1.6;

// one bright light in each tip and small ones around it
function lights(tips: Float32Array): BufferGeometry {
  const random = randomOf('memory');
  const places: number[] = [];
  const sizes: number[] = [];
  for (let tip = 0; tip < tips.length; tip += 3)
    for (let index = 0; index < perTip; index += 1) {
      const reach = index ? spread : 0;
      for (let axis = 0; axis < 3; axis += 1)
        places.push(tips[tip + axis]! + between(random, -reach, reach));
      sizes.push(index ? random() * 0.5 : 1);
    }
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new BufferAttribute(new Float32Array(places), 3));
  geometry.setAttribute('s', new BufferAttribute(new Float32Array(sizes), 1));
  return geometry;
}

const vertexShader = /* glsl */ `
attribute float s;
uniform float uClock;
uniform float uPixels;
uniform float uHot;
uniform float uDots;
varying float vBright;
void main() {
  vec4 seen = modelViewMatrix * vec4(position, 1.);
  gl_Position = projectionMatrix * seen;
  gl_PointSize = max(1.5, uPixels * (.03 + .075 * s) * (1. + uHot * .5) / -seen.z);
  // among the dots they stand still
  float twinkle = mix(.65 + .35 * sin(uClock * 1.6 + position.x * 9. + position.y * 7.), .82, uDots);
  vBright = (.35 + .65 * s) * twinkle * (1. + uHot);
}`;

const fragmentShader = /* glsl */ `
uniform float uDots;
varying float vBright;
${inkChunk}
void main() {
  float d = length(gl_PointCoord - .5) * 2.;
  float disc = exp(-d * d * 7.) * .8 + smoothstep(.34, .2, d) * .7;
  gl_FragColor = ink(vec3(1.), vBright * disc * step(d, 1.), uDots);
}`;

export function createMemoryLights(shared: Shared, tips: Float32Array): Effect & { glow(): void } {
  const uniforms = { ...uniformsOf(shared), uClock: { value: 0 }, uHot: { value: 0 } };
  const points = new Points(
    lights(tips),
    new ShaderMaterial({
      uniforms,
      transparent: true,
      depthWrite: false,
      premultipliedAlpha: true,
      vertexShader,
      fragmentShader,
    }),
  );
  const hot: Spring = { value: 0, speed: 0 };
  let heat = 0;
  return {
    object: points,
    glow() {
      heat = flare;
    },
    step({ motion, time, seconds }) {
      if (motion) {
        uniforms.uClock.value = time;
        heat *= Math.exp(-seconds * pace.glowFade);
        pull(hot, heat, pace.lightRate, seconds);
      } else {
        heat = 0;
        settle(hot, 0);
      }
      uniforms.uHot.value = hot.value;
    },
    destroy: () => free(points),
  };
}
