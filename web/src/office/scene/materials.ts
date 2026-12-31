import {
  AdditiveBlending,
  DoubleSide,
  MeshBasicMaterial,
  MeshStandardMaterial,
  ShaderMaterial,
  type Material,
  type MeshStandardMaterialParameters,
} from 'three';
import { focusChunk, inFrontChunk, lampChunk } from './chunks';
import type { Finish } from './kit';
import { rampChunk } from './ramp';
import { uniformsOf, type Shared } from './shared';

export type Materials = Readonly<Record<Finish | 'person' | 'cone' | 'line', Material>>;

export interface Surface {
  rim?: number; // light on the edges seen from the side
  person?: boolean; // lit like skin and cloth, not like the house
}

const vertexHead = /* glsl */ `
#include <common>
varying vec3 vPlace;
varying vec3 vFacing;`;

const vertexPlace = /* glsl */ `
#include <project_vertex>
vec4 placed = vec4(transformed, 1.);
vec3 facing = objectNormal;
#ifdef USE_INSTANCING
  placed = instanceMatrix * placed;
  facing = mat3(instanceMatrix) * facing;
#endif
vPlace = (modelMatrix * placed).xyz;
vFacing = normalize(mat3(modelMatrix) * facing);`;

const fragmentHead = /* glsl */ `
#include <common>
varying vec3 vPlace;
varying vec3 vFacing;
uniform sampler2D uLightMap;
uniform sampler2D uContactMap;
uniform vec2 uMapPlace;
uniform vec2 uMapSize;
uniform float uDots;
uniform float uZoom;
vec2 mapAt() {
  return (vPlace.xz - uMapPlace) / uMapSize;
}
vec3 frontNormal() {
  return normalize(vFacing) * (gl_FrontFacing ? 1. : -1.);
}`;

const houseShade = /* glsl */ `
if (vPlace.y < .04 && normal.y > .5)
  shade = (.046 + .19 * tone + .05 * light) * (1. - .5 * texture2D(uContactMap, at).r);
else
  shade = .045 + (.11 * max(normal.y, 0.) + .062 * max(normal.z, 0.) + .04 * abs(normal.x)) * (.55 + 1.35 * tone) * (.8 + .5 * light);`;

const personShade = /* glsl */ `
shade = .045 + mix(.24, .42, smoothstep(120., 340., uZoom)) * tone * (.12 + .88 * max(0., dot(normal, lampFrom)));`;

// the dark body behind the dots
const darkBody = (person: boolean) => /* glsl */ `
${focusChunk}
${rampChunk}
${person ? lampChunk : ''}
vec3 darkBody() {
  vec3 normal = frontNormal();
  vec2 at = mapAt();
  float light = texture2D(uLightMap, at).r;
  float tone = .5;
  float shade;
  light *= light;
  #ifdef USE_MAP
    tone = sqrt(texture2D(map, vMapUv).r);
  #endif
  #ifdef USE_COLOR
    tone = sqrt(vColor.r);
  #endif
  ${person ? personShade : houseShade}
  return onRamp(mix(voidLevel, shade, focus(vPlace.xz)));
}
void main() {
  if (uDots > .995) {
    gl_FragColor = vec4(darkBody(), 1.);
    return;
  }`;

// the painted lamps of the floor plan and the contact shadows
const paintedLight = ({ rim = 0, person = false }: Surface) => /* glsl */ `
#include <lights_fragment_end>
{
  vec2 at = mapAt();
  vec3 painted = texture2D(uLightMap, at).rgb;
  painted *= painted;
  vec3 facing = frontNormal();
  float up = max(facing.y, 0.);
  float y = vPlace.y;
  float fromCeiling = painted.r * (.3 + .7 * up) * smoothstep(3.1, 2.3, y) * (.62 + .38 * smoothstep(0., 1.6, y));
  float fromLamp = painted.g * (.25 + .75 * up) * (y < .7 ? .32 : exp(-pow((y - .76) / .42, 2.)));
  ${person ? 'fromCeiling *= .62;\n  fromLamp *= .12;' : ''}
  float fromScreen = ${person ? '.42 * ' : ''}painted.b * (.55 + .45 * abs(facing.z)) * exp(-pow((y - 1.08) / .42, 2.));
  float contact = y < .04 ? 1. - .82 * texture2D(uContactMap, at).r : 1.;
  reflectedLight.indirectDiffuse += diffuseColor.rgb * (fromCeiling * (y < .04 ? 4.6 : 2.1) + fromLamp * 3.2 + fromScreen * 1.5) * contact;
  reflectedLight.directDiffuse *= contact;
  reflectedLight.indirectDiffuse *= contact;
  reflectedLight.indirectSpecular *= mix(.35, 1., contact);
  ${
    rim
      ? `float side = pow(1. - abs(dot(normalize(vViewPosition), normal)), 2.6);
  reflectedLight.indirectDiffuse += vec3(side * ${rim.toFixed(2)}) * (.35 + fromCeiling + fromLamp);`
      : ''
  }
}`;

export function lit<M extends MeshStandardMaterial>(
  material: M,
  shared: Shared,
  surface: Surface = {},
): M {
  material.onBeforeCompile = (shader) => {
    Object.assign(shader.uniforms, uniformsOf(shared));
    shader.vertexShader = shader.vertexShader
      .replace('#include <common>', vertexHead)
      .replace('#include <project_vertex>', vertexPlace);
    shader.fragmentShader = shader.fragmentShader
      .replace('#include <common>', fragmentHead)
      .replace('void main() {', darkBody(surface.person ?? false))
      .replace('#include <lights_fragment_end>', paintedLight(surface))
      .replace(
        '#include <dithering_fragment>',
        '#include <dithering_fragment>\ngl_FragColor.rgb = mix(gl_FragColor.rgb, darkBody(), uDots);',
      );
  };
  material.customProgramCacheKey = () => `lit ${surface.rim ?? 0} ${surface.person ?? false}`;
  return material;
}

// glows fade to a dim tone behind the dots
function glowing(shared: Shared): MeshBasicMaterial {
  const material = new MeshBasicMaterial({ vertexColors: true });
  material.onBeforeCompile = (shader) => {
    shader.uniforms.uDots = shared.dots;
    shader.fragmentShader =
      'uniform float uDots;\n' +
      rampChunk +
      shader.fragmentShader.replace(
        '#include <dithering_fragment>',
        'gl_FragColor.rgb = mix(gl_FragColor.rgb, onRamp(.2), uDots);',
      );
  };
  return material;
}

const glass = () =>
  new MeshStandardMaterial({
    roughness: 0.06,
    metalness: 0.1,
    transparent: true,
    opacity: 0.055,
    depthWrite: false,
    side: DoubleSide,
  });

const lightCone = (shared: Shared) =>
  new ShaderMaterial({
    uniforms: { uDots: shared.dots },
    transparent: true,
    depthWrite: false,
    side: DoubleSide,
    blending: AdditiveBlending,
    vertexShader: /* glsl */ `
      attribute float t;
      attribute float on;
      varying float vAlong;
      varying float vOn;
      varying vec3 vFacing;
      varying vec3 vView;
      void main() {
        vAlong = t;
        vOn = on;
        vec4 seen = modelViewMatrix * vec4(position, 1.);
        vFacing = normalMatrix * normal;
        vView = -seen.xyz;
        gl_Position = projectionMatrix * seen;
      }`,
    fragmentShader: /* glsl */ `
      uniform float uDots;
      varying float vAlong;
      varying float vOn;
      varying vec3 vFacing;
      varying vec3 vView;
      void main() {
        float face = pow(abs(dot(normalize(vFacing), normalize(vView))), 1.4);
        gl_FragColor = vec4(vec3(.42 * pow(1. - vAlong, 1.7) * face * vOn * (1. - uDots)), 1.);
      }`,
  });

// drawn edges, the minor ones only up close
const edgeLines = (shared: Shared) =>
  new ShaderMaterial({
    uniforms: { uDots: shared.dots, uBias: shared.bias },
    transparent: true,
    depthWrite: false,
    vertexShader: /* glsl */ `
      attribute vec2 e;
      uniform float uDots;
      varying float vBright;
      ${inFrontChunk}
      void main() {
        vec4 seen = modelViewMatrix * vec4(position, 1.);
        float far = -seen.z * .52;
        gl_Position = projectionMatrix * inFront(seen);
        vBright = (1. - uDots) * e.x * mix(1., smoothstep(26., 7., far), e.y);
      }`,
    fragmentShader: /* glsl */ `
      varying float vBright;
      void main() {
        if (vBright < .01) discard;
        gl_FragColor = vec4(vec3(.82), vBright);
      }`,
  });

export function createMaterials(shared: Shared): Materials {
  const painted = (look: MeshStandardMaterialParameters, surface?: Surface) =>
    lit(new MeshStandardMaterial({ vertexColors: true, ...look }), shared, surface);
  return {
    matte: painted({ roughness: 0.82, metalness: 0 }),
    gloss: painted({ roughness: 0.28, metalness: 0.05 }),
    metal: painted({ roughness: 0.34, metalness: 0.85 }),
    cloth: painted({ roughness: 1, metalness: 0 }, { rim: 0.12 }),
    leaf: painted({ roughness: 0.6, metalness: 0, side: DoubleSide }, { rim: 0.1 }),
    glass: glass(),
    glow: glowing(shared),
    person: painted({ roughness: 0.74, metalness: 0 }, { rim: 0.38, person: true }),
    cone: lightCone(shared),
    line: edgeLines(shared),
  };
}
