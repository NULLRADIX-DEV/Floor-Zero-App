import { ShaderMaterial, Vector2, type IUniform, type Texture } from 'three';
import { focusChunk, lampChunk } from '../../scene/chunks';
import { rampChunk } from '../../scene/ramp';
import { uniformsOf, type Shared } from '../../scene/shared';
import { bones } from '../../figure/skeleton';
import { kind, shownAt, stepsPerDoubling } from './cloud';

// what only the points read, the view writes it
export interface DotUniforms {
  uView: IUniform<Vector2>; // css pixels of the picture
  uPointer: IUniform<Vector2>; // from the middle, y up
  uPush: IUniform<number>; // 1 gives way to the pointer
  uSize: IUniform<number>;
  uRatio: IUniform<number>;
  uName: IUniform<number>; // brightness of the name, readable only from its side
  uThere: IUniform<number>; // fades the office in once all of it is on the graphics card
}

export interface Person {
  bones: IUniform<Texture | null>;
  level: IUniform<number>; // brightness, 1 works
  glow: IUniform<number>; // 1 brightens at the height of a message
  there: IUniform<number>; // fades a newcomer in
}

// below this zoom many points share a pixel, so fewer are drawn and the tones stay
const farZoom = 23.5;

const pointHead = /* glsl */ `
uniform float uDots;
uniform vec2 uView;
uniform vec2 uPointer;
uniform float uPush;
uniform float uRatio;
uniform float uZoom;
uniform float uSize;
attribute vec4 facing;
attribute vec4 look;
varying float vBright;
const vec4 away = vec4(2., 2., 2., 1.);
${focusChunk}
${lampChunk}

// four numbers of chance for every point, from its place in the list
vec4 chanceOfPoint() {
  uint mixed = uint(gl_VertexID) * 747796405u + 2891336453u;
  mixed = ((mixed >> ((mixed >> 28u) + 4u)) ^ mixed) * 277803737u;
  mixed = (mixed >> 22u) ^ mixed;
  return vec4(mixed & 255u, (mixed >> 8u) & 255u, (mixed >> 16u) & 255u, mixed >> 24u) / 255.;
}

// 1 for the points a far picture keeps, as many per pixel as at farZoom, evenly along the list
float kept() {
  float share = min(1., pow(uZoom / ${farZoom.toFixed(1)}, 2.));
  float turn = float((uint(gl_VertexID) * 2654435769u) >> 8u) / 16777216.;
  return clamp((share * 1.1 - turn) / (share * .1 + 1e-6), 0., 1.);
}

// how strong the point is at this zoom, soft fades a grid in over a wider range
float shown(float soft) {
  float from = look.z < .5 ? 0. : exp2(look.z / ${stepsPerDoubling}.);
  float near = smoothstep(${shownAt} - soft, 1.12 + soft, from < .5 ? 2. : uZoom / from);
  // loose points stay faint, the gathering must not flare up
  return look.x / 127. * uDots * uDots * near * kept();
}

// the points gather from the air
vec3 gathered(vec3 place) {
  vec4 chance = chanceOfPoint();
  float loose = 1. - uDots;
  vec3 aside = (chance.yzw - .5) * vec3(11., 8., 11.) * (.2 + chance.x) + vec3(0., 2.5 * chance.x, 0.);
  return place + aside * loose * loose;
}

vec4 onScreen(vec3 place, float force) {
  vec4 seen = viewMatrix * vec4(place, 1.);
  seen.z += .02;
  vec4 clip = projectionMatrix * seen;
  vec2 off = clip.xy / clip.w * uView * .5 - uPointer;
  float near = length(off);
  if (near < 80. && near > .01)
    clip.xy += off / near * (1. - near / 80.) * (1. - near / 80.) * uPush * force * 2. / uView * clip.w;
  return clip;
}

// a soft point never gets so small that it flickers, a fainter one stands for a smaller
void draw(vec3 place, float bright, float force) {
  float wanted = look.y / 64. * uSize * uRatio;
  float wide = max(wanted * 1.4, 2.2);
  vBright = bright * focus(place.xz) * min(1., wanted * wanted * .8);
  gl_Position = onScreen(gathered(place), force);
  gl_PointSize = wide;
}`;

const stillShader = /* glsl */ `
${pointHead}
uniform sampler2D uLightMap;
uniform vec2 uMapPlace;
uniform vec2 uMapSize;
uniform float uName;
uniform float uThere;
void main() {
  float kind = look.w;
  float bright = shown(kind == ${kind.floor}. ? .3 : 0.) * uThere;
  if (bright < .004) {
    gl_Position = away;
    return;
  }
  vec3 place = (modelMatrix * vec4(position, 1.)).xyz;
  vec3 painted = texture2D(uLightMap, (place.xz - uMapPlace) / uMapSize).rgb;
  painted *= painted;
  if (dot(facing.xyz, facing.xyz) > .1) bright *= lamp(normalize(mat3(modelMatrix) * facing.xyz));
  if (kind == ${kind.edge}. || kind == ${kind.form}.) bright *= .9 + .25 * painted.r + .15 * painted.b;
  if (kind == ${kind.name}.) bright *= uName;
  draw(place, bright, kind == ${kind.edge}. ? 2.5 : 0.);
}`;

const head = bones.findIndex((bone) => bone.name === 'head');

const bodyShader = /* glsl */ `
${pointHead}
uniform highp sampler2D bones;
uniform float level;
uniform float glow;
uniform float there;
mat4 boneAt(int bone) {
  int wide = textureSize(bones, 0).x;
  ivec2 at = ivec2(bone * 4 % wide, bone * 4 / wide);
  return mat4(
    texelFetch(bones, at, 0),
    texelFetch(bones, at + ivec2(1, 0), 0),
    texelFetch(bones, at + ivec2(2, 0), 0),
    texelFetch(bones, at + ivec2(3, 0), 0)
  );
}
void main() {
  float bright = shown(0.);
  if (bright < .004) {
    gl_Position = away;
    return;
  }
  mat4 joint = boneAt(int(look.w));
  vec3 place = (joint * vec4(position, 1.)).xyz;
  vec3 normal = normalize(mat3(joint) * facing.xyz);
  float front = dot(normal, normalize(cameraPosition - place));
  if (front < -.1) {
    gl_Position = away;
    return;
  }
  float face = int(look.w) == ${head} ? 1.2 : 1.;
  bright *= face * (.65 + .45 * lamp(normal)) * (.45 + .65 * level) + .2 * pow(1. - max(front, 0.), 3.) * level;
  draw(place, min(bright * (1. + .5 * glow), 1.) * there, 2.5);
}`;

// ink over the ground: where points overlap nothing gets brighter than near
const fragmentShader = /* glsl */ `
varying float vBright;
${rampChunk}
void main() {
  float middle = length(gl_PointCoord - .5);
  gl_FragColor = vec4(onRamp(nearLevel), clamp(vBright, 0., 1.) * smoothstep(.5, .3, middle));
}`;

export function createDotShaders(shared: Shared) {
  const dots: DotUniforms = {
    uView: { value: new Vector2(1, 1) },
    uPointer: { value: new Vector2(9e3, 9e3) },
    uPush: { value: 0 },
    uSize: { value: 1 },
    uRatio: { value: 1 },
    uName: { value: 1 },
    uThere: { value: 1 },
  };
  const points = (vertexShader: string, own: Record<string, IUniform>) =>
    new ShaderMaterial({
      uniforms: { ...uniformsOf(shared), ...dots, ...own },
      transparent: true,
      depthWrite: false,
      vertexShader,
      fragmentShader,
    });
  return {
    dots,
    still: points(stillShader, {}),
    body: (person: Person) => points(bodyShader, { ...person }),
  };
}
