// other rooms get darker, q is x and z on the floor
export const focusChunk = /* glsl */ `
uniform vec4 uRoom;
uniform float uDim;
float focus(vec2 q) {
  bool inside = q.x > uRoom.x - .1 && q.x < uRoom.z + .1 && q.y > uRoom.y - .1 && q.y < uRoom.w + .1;
  return mix(1., inside ? 1. : .22, uDim);
}`;

// how many dots a picture of this size in metres gets
export const cellsChunk = /* glsl */ `
uniform float uZoom;
vec2 cells(vec2 size, vec2 most, float gap) {
  float zoom = exp2(floor(log2(uZoom) * 2.) / 2.);
  return clamp(floor(size * zoom / gap), vec2(5.), most);
}`;

export const dotAtChunk = /* glsl */ `
float dotAt(vec2 at, vec2 count) {
  return smoothstep(.52, .3, length(fract(at * count) - .5));
}`;

// the one light of the dotted view
export const lampChunk = /* glsl */ `
const vec3 lampFrom = vec3(-.4618, .6928, .5542);
float lamp(vec3 normal) {
  return .2 + .8 * max(0., dot(normal, lampFrom));
}`;

// lines and lamps come a little towards the camera, out of their surface
export const inFrontChunk = /* glsl */ `
uniform float uBias;
vec4 inFront(vec4 seen) {
  return vec4(seen.xyz * (1. - .012 / length(seen.xyz) - uBias), seen.w);
}`;
