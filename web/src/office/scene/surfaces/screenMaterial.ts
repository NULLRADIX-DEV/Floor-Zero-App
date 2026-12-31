import { CanvasTexture, DoubleSide, ShaderMaterial, type Texture } from 'three';
import type { ScreenKind } from '../../floor/shapes';
import { cellsChunk, dotAtChunk, focusChunk } from '../chunks';
import { rampChunk } from '../ramp';
import { uniformsOf, type Shared } from '../shared';
import { atlasColumns, screenKinds } from './screens';

export function atlasTexture(canvas: HTMLCanvasElement | OffscreenCanvas): Texture {
  const texture = new CanvasTexture(canvas);
  texture.flipY = false;
  texture.anisotropy = 8;
  return texture;
}

const isKind = (name: ScreenKind) => `k == ${screenKinds.indexOf(name)}.`;
const columns = `${atlasColumns}.`;

const vertexShader = /* glsl */ `
attribute float kind;
attribute float seed;
attribute float power;
attribute vec2 size;
varying vec2 vAt;
varying vec2 vSize;
varying vec2 vFloorAt;
varying float vKind;
varying float vSeed;
varying float vPower;
void main() {
  vAt = vec2(uv.x, 1. - uv.y);
  vSize = size;
  vFloorAt = position.xz;
  vKind = kind;
  vSeed = seed;
  vPower = power;
  vec4 seen = modelViewMatrix * vec4(position, 1.);
  seen.xyz *= 1. - .004 / length(seen.xyz);
  gl_Position = projectionMatrix * seen;
}`;

const fragmentShader = /* glsl */ `
uniform sampler2D atlas;
uniform float uTime;
uniform float uDots;
varying vec2 vAt;
varying vec2 vSize;
varying vec2 vFloorAt;
varying float vKind;
varying float vSeed;
varying float vPower;
${focusChunk}
${cellsChunk}
${dotAtChunk}
${rampChunk}
void main() {
  vec2 u = vAt;
  vec2 gx = dFdx(vAt);
  vec2 gy = dFdy(vAt);
  vec2 n = cells(vSize, vec2(150., 100.), 2.7);
  float ring = 1.;
  if (uDots > .5) {
    ring = dotAt(u, n);
    u = (floor(u * n) + .5) / n;
    gx = vec2(.7 / n.x, 0.);
    gy = vec2(0., .7 / n.y);
  }
  vec2 q = u;
  float k = floor(vKind + .5);
  float shine = 0.;
  if ((${isKind('editor')} && u.x > .19) || ${isKind('terminal')}) {
    float line = floor((uTime + vSeed) * (.35 + fract(vSeed) * .5));
    q.y = fract(u.y + line * .0365);
  }
  if (${isKind('numbers')})
    shine = .5 * smoothstep(.01, .0, abs(u.x - fract(uTime * .05 + vSeed) * .58 - .04)) * step(.34, u.y);
  if (${isKind('film')}) {
    shine = .8 * smoothstep(.004, .0, abs(u.x - fract(uTime * .04 + vSeed))) * step(.58, u.y);
    if (u.y < .5) q.x = u.x + .02 * sin(uTime * .4 + vSeed);
  }
  if (${isKind('game')}) q.x = u.x + .05 * sin(floor(uTime * 2.) * .7) * step(.12, u.y) * step(u.y, .7);
  if (${isKind('model')}) q.x = u.x + .03 * sin(uTime * .5 + vSeed);
  vec2 cell = vec2(mod(k, ${columns}), floor(k / ${columns}));
  vec2 inAtlas = (cell + clamp(q, .004, .996)) / ${columns};
  vec3 c = textureGrad(atlas, inAtlas, gx / ${columns}, gy / ${columns}).rgb * 1.12 + shine;
  c = c * vPower + vec3(.045) + .05 * (1. - vPower) * smoothstep(.4, 0., abs(u.x - u.y));
  if (uDots > .5) c = onRamp(mix(voidLevel, .06 + max(c.g - .13, 0.) * 2. * ring, focus(vFloorAt)));
  gl_FragColor = vec4(c, 1.);
}`;

export function screenMaterial(atlas: Texture, shared: Shared): ShaderMaterial {
  return new ShaderMaterial({
    side: DoubleSide,
    uniforms: { ...uniformsOf(shared), atlas: { value: atlas } },
    vertexShader,
    fragmentShader,
  });
}
