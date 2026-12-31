import {
  BufferAttribute,
  BufferGeometry,
  DynamicDrawUsage,
  Points,
  ShaderMaterial,
  type IUniform,
  type Vector3,
} from 'three';
import { pace } from '../../../motion/pace';
import { rampChunk } from '../ramp';

const never = -99;
// metres across, wide enough that the ring stays round a head
const across = 0.8;

export interface BurstUniforms {
  uClock: IUniform<number>;
  uPixels: IUniform<number>;
  uRatio: IUniform<number>;
  uShown: IUniform<number>;
}

const vertexShader = /* glsl */ `
attribute float start;
uniform float uClock;
uniform float uPixels;
uniform float uRatio;
varying float vAge;
void main() {
  vAge = (uClock - start) / ${pace.streamLength.toFixed(3)};
  vec4 seen = modelViewMatrix * vec4(position, 1.);
  gl_Position = projectionMatrix * seen;
  gl_PointSize = clamp(uPixels * ${across.toFixed(2)} / -seen.z, 40. * uRatio, 640. * uRatio);
  if (vAge < 0. || vAge >= 1.) gl_Position = vec4(2., 2., 2., 1.);
}`;

// a soft ring of dots that swells from nothing, opens and goes, its middle stays free
const fragmentShader = /* glsl */ `
uniform float uShown;
varying float vAge;
${rampChunk}
void main() {
  vec2 at = gl_PointCoord * 2. - 1.;
  float reach = length(at);
  float open = mix(.5, .84, 1. - pow(1. - vAge, 3.));
  float apart = 6.28318 / 14.;
  float angle = floor(atan(at.y, at.x) / apart + .5) * apart;
  float dots = smoothstep(.14, .06, length(at - open * vec2(cos(angle), sin(angle))));
  float ring = smoothstep(.05, .01, abs(reach - open)) * .4;
  float glow = smoothstep(.14, 0., abs(reach - open)) * .25;
  float life = smoothstep(0., .12, vAge) * (1. - vAge * vAge);
  float cover = max(max(dots, ring), glow) * life * uShown;
  gl_FragColor = vec4(onRamp(nearLevel) * cover, cover);
}`;

// a ring where a message has arrived, one for every stream that can fly
export function createBursts(uniforms: BurstUniforms, capacity: number) {
  const places = new BufferAttribute(new Float32Array(capacity * 3), 3).setUsage(DynamicDrawUsage);
  const starts = new BufferAttribute(new Float32Array(capacity).fill(never), 1).setUsage(
    DynamicDrawUsage,
  );
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', places);
  geometry.setAttribute('start', starts);
  const points = new Points(
    geometry,
    new ShaderMaterial({
      uniforms: { ...uniforms },
      transparent: true,
      depthTest: false,
      depthWrite: false,
      premultipliedAlpha: true,
      vertexShader,
      fragmentShader,
    }),
  );
  points.frustumCulled = false;
  points.renderOrder = 7;
  const spots = new Array<Vector3 | null>(capacity).fill(null);

  return {
    object: points,
    // the spot may move on, the ring goes with it
    add(slot: number, spot: Vector3, at: number): void {
      spots[slot] = spot;
      starts.setX(slot, at);
      starts.needsUpdate = true;
    },
    follow(): void {
      spots.forEach((spot, slot) => spot && places.setXYZ(slot, spot.x, spot.y, spot.z));
      places.needsUpdate = true;
    },
    clear(): void {
      spots.fill(null);
      starts.array.fill(never);
      starts.needsUpdate = true;
    },
  };
}
