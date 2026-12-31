import {
  BoxGeometry,
  DynamicDrawUsage,
  InstancedBufferAttribute,
  InstancedMesh,
  Matrix4,
  NoBlending,
  NormalBlending,
  ShaderMaterial,
} from 'three';
import { linear } from '../../tone';
import type { Lens } from '../../views/view';
import type { Shared } from '../shared';
import { noiseChunk } from './chunks';
import { houses, plot } from './cityHouses';
import { drawOrder, type Shown } from './citySight';
import { night, type Daylight } from './daylight';
import { free, type Effect } from './effect';

const street = -46;

const vertexShader = /* glsl */ `
attribute vec3 aHouse;
varying vec3 vPlace, vNormal, vSide;
flat varying float vSeed, vShown;
flat varying vec2 vAcross;
void main() {
  vec4 placed = modelMatrix * instanceMatrix * vec4(position, 1.);
  vPlace = placed.xyz;
  vNormal = normal;
  vSide = vec3(instanceMatrix[0][0], instanceMatrix[1][1], instanceMatrix[2][2]) * (position + .5);
  vSeed = fract(instanceMatrix[3][0] * .173 + instanceMatrix[3][2] * .319);
  vShown = aHouse.x;
  vAcross = aHouse.yz;
  gl_Position = projectionMatrix * viewMatrix * placed;
}`;

const fragmentShader = /* glsl */ `
varying vec3 vPlace, vNormal, vSide;
flat varying float vSeed, vShown;
flat varying vec2 vAcross;
uniform float uDots;
uniform float uLit;
uniform float uSky;
uniform vec2 uPlot;
${noiseChunk}
float cellNoise(vec3 cell) {
  return noise(dot(cell, vec3(12.9, 78.2, 37.7)));
}
void main() {
  // the further from the plot, the more of the dark
  vec2 away = max(mix(-vPlace.xz, vPlace.xz - uPlot, vAcross), 0.);
  float far = smoothstep(95., 8., length(away));
  float deep = smoothstep(-34., -4., vPlace.y);
  vec3 tone = vec3(.0042);
  if (abs(vNormal.y) < .5) {
    bool side = abs(vNormal.x) > .5;
    vec2 cell = vec2(side ? vSide.z : vSide.x, vSide.y) / vec2(1.05, 1.5);
    vec2 part = fract(cell);
    vec2 soft = fwidth(cell);
    float sharp = 1. - smoothstep(.25, .9, max(soft.x, soft.y));
    float pane = smoothstep(.16, .16 + soft.x, part.x) * smoothstep(.84 + soft.x, .84, part.x)
      * smoothstep(.22, .22 + soft.y, part.y) * smoothstep(.8 + soft.y, .8, part.y);
    float chance = cellNoise(vec3(floor(cell), vSeed * 50. + vNormal.x * 3.));
    float bright = step(1. - uLit, chance) * (.25 + .75 * cellNoise(vec3(floor(cell), vSeed * 9.)));
    tone += mix(.009, pane * bright * .085 + pane * .002, sharp);
    tone *= side ? .75 : 1.;
  } else tone += .003;
  vec3 sky = vec3(uSky, uSky, uSky * 1.083);
  gl_FragColor = vec4(mix(sky, tone, far * deep * (1. - uDots)), vShown);
  #include <colorspace_fragment>
}`;

export function createCity(shared: Shared): Effect & { daylight(day: Daylight): void } {
  const uniforms = {
    uDots: shared.dots,
    uLit: { value: night.windows },
    uSky: { value: linear(night.sky) },
    uPlot: { value: [plot.width, plot.depth] },
  };
  const box = new BoxGeometry();
  // per house: how much of it is there, and from which end its distance counts
  const about = new InstancedBufferAttribute(new Float32Array(houses.length * 3), 3);
  about.setUsage(DynamicDrawUsage);
  box.setAttribute('aHouse', about);
  // in the see-through pass, so that switching the blending needs no new shader
  const material = new ShaderMaterial({
    uniforms,
    vertexShader,
    fragmentShader,
    transparent: true,
  });
  const mesh = new InstancedMesh(box, material, houses.length);
  mesh.instanceMatrix.setUsage(DynamicDrawUsage);
  // before all that is see-through in the office
  mesh.renderOrder = -1;
  mesh.frustumCulled = false;

  const place = new Matrix4();
  const put = (list: readonly Shown[]) => {
    for (const [index, { house, shown }] of list.entries()) {
      const height = house.top - street;
      place
        .makeScale(house.width, height, house.depth)
        .setPosition(house.x, house.top - height / 2, house.z);
      mesh.setMatrixAt(index, place);
      about.setXYZ(index, shown, +house.turned[0], +house.turned[1]);
    }
    mesh.count = list.length;
    // blended only while a house fades as the office turns
    material.blending = list.some(({ shown }) => shown < 1) ? NormalBlending : NoBlending;
    mesh.instanceMatrix.needsUpdate = true;
    about.needsUpdate = true;
  };
  // until the first frame, so that all of it is uploaded
  put(houses.map((house) => ({ house, shown: 1 })));

  let seen = '';
  const arrange = (lens: Lens) => {
    const now = [lens.x, lens.y, lens.z, lens.distance, lens.azimuth, lens.polar].join();
    if (now === seen) return;
    seen = now;
    put(drawOrder(houses, lens));
  };

  return {
    object: mesh,
    step: ({ lens }) => {
      mesh.visible = shared.dots.value < 1;
      if (mesh.visible) arrange(lens);
    },
    daylight(day) {
      uniforms.uLit.value = day.windows;
      uniforms.uSky.value = linear(day.sky);
    },
    destroy() {
      free(mesh);
      mesh.dispose();
    },
  };
}
