import { BufferAttribute, BufferGeometry, Points, ShaderMaterial } from 'three';
import { pace } from '../../../motion/pace';
import { randomOf } from '../../random';
import { inFrontChunk } from '../chunks';
import { rampChunk } from '../ramp';
import { uniformsOf, type Shared } from '../shared';
import { discChunk, noiseChunk } from './chunks';
import { free, type Effect } from './effect';

const vertexShader = /* glsl */ `
attribute float s;
uniform float uClock;
uniform float uPixels;
uniform float uDots;
varying float vBright;
${noiseChunk}
${inFrontChunk}
void main() {
  vec4 seen = inFront(modelViewMatrix * vec4(position, 1.));
  gl_Position = projectionMatrix * seen;
  gl_PointSize = max(1.4, uPixels * .017 / -seen.z);
  float tick = floor(uClock * (2. + s * 9.) + s * 40.);
  // among the dots they stand still
  vBright = mix(.25 + .95 * step(.42, noise(tick * 12.9 + s * 78.2)), .8, uDots);
}`;

const fragmentShader = /* glsl */ `
uniform float uDots;
varying float vBright;
${rampChunk}
void main() {
  ${discChunk}
  gl_FragColor = vec4(mix(vec3(vBright), onRamp(vBright), uDots), 1.);
}`;

export function createRacks(shared: Shared, leds: Float32Array): Effect {
  const random = randomOf('leds');
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new BufferAttribute(leds.slice(), 3));
  geometry.setAttribute(
    's',
    new BufferAttribute(Float32Array.from({ length: leds.length / 3 }, random), 1),
  );
  const uniforms = { ...uniformsOf(shared), uClock: { value: 0 } };
  const points = new Points(
    geometry,
    new ShaderMaterial({
      uniforms,
      transparent: true,
      depthWrite: false,
      vertexShader,
      fragmentShader,
    }),
  );
  return {
    object: points,
    step({ motion, time }) {
      if (motion) uniforms.uClock.value = time % pace.clockWrap;
    },
    destroy: () => free(points),
  };
}
